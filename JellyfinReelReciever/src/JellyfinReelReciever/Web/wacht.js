// Wachtscherm zoals de webplayer van ReelStreamer: poster, stappen en bij lange wachttijd een bioscooptrailer.
(function () {
    'use strict';
    var SLEUTEL = 'reelstreamer.trailers.gezien';
    var STAPPEN = [['downloaden', 'Downloaden'], ['herstellen', 'Repareren'], ['uitpakken', 'Uitpakken'], ['afspelen', 'Afspelen']];
    var LADEN = 'Laden… De eerste keer leest ReelStreamer de bestanden van de release. Dat kan tot een halve minuut duren.';
    var GECOMPRIMEERD = '⚠ Archief is gecomprimeerd: kan niet direct streamen. ReelStreamer downloadt hem eerst; daarna begint de film vanzelf.';
    var WACHTWOORD = 'Deze NZB bevat een wachtwoord; de server probeert dat eerst automatisch.';
    var scherm, intro, trailers, nr, speler, gevraagd, bezig, gesprongen, getipt;

    function el(tag, stijl, tekst) {
        var e = document.createElement(tag);
        if (stijl) e.style.cssText = stijl;
        if (tekst) e.textContent = tekst;
        return e;
    }

    function gezien() {
        try { return JSON.parse(localStorage.getItem(SLEUTEL) || '[]').slice(-200); } catch (e) { return []; }
    }

    function api(pad) {
        return ApiClient.getJSON(ApiClient.getUrl('JellyfinReelReciever/' + pad));
    }

    function weg() {
        if (speler) { try { speler.destroy(); } catch (e) { } speler = null; }
        if (scherm) scherm.root.remove();
        scherm = null; intro = null;
    }

    function bouw() {
        var root = el('div', 'position:fixed;inset:0;z-index:99999;background:#111827;color:#fff;display:flex;align-items:center;justify-content:center;gap:4vw;padding:3vh 4vw;overflow:hidden');
        var waas = el('div', 'position:absolute;inset:-40px;background-size:cover;background-position:center;filter:blur(30px) brightness(.35)');
        var poster = el('img', 'position:relative;max-height:85vh;max-width:30vw;border-radius:8px');
        var tekst = el('div', 'position:relative;width:52vw;max-height:94vh;overflow:auto');
        var titel = el('h2', 'margin:0 0 .3em'), kop = el('h3', 'margin:0 0 .8em;color:#f59e0b'), trailer = el('div'), stappen = el('div'), tips = el('div');
        var reden = el('p', 'color:#fcd34d'), slot = el('p', 'font-size:.85em');
        [titel, kop, reden, trailer, stappen, slot, tips].forEach(function (x) { tekst.appendChild(x); });
        root.appendChild(waas); root.appendChild(poster); root.appendChild(tekst);
        document.body.appendChild(root);
        return { root: root, waas: waas, poster: poster, titel: titel, kop: kop, reden: reden, trailer: trailer, stappen: stappen, slot: slot, tips: tips };
    }

    function rest(d) {
        if (!d || !d.Totaal || !d.Snelheid) return null;
        return d.RestSeconden || Math.ceil((d.Totaal - d.Gedaan) / d.Snelheid);
    }

    function gb(b) {
        var n = b >= 10737418240 ? 1 : 2;
        return (b / 1073741824).toLocaleString('nl-NL', { minimumFractionDigits: n, maximumFractionDigits: n }) + ' GB';
    }

    function uitleg(i, nu, d) {
        var mist = (d && d.Ontbrekend) || 0;
        if (i === 0) {
            if (i === nu) return meting(d) + (mist ? ' · ' + mist + ' stukjes ontbreken' : '');
            return i < nu && d && d.Grootte ? gb(d.Grootte) : '';
        }
        if (i === 1) {
            if (d && d.Fase === 'herstellen') return (mist ? mist + ' stukjes · ' : '') + 'PAR2 herstellen';
            if (i < nu) return mist ? 'hersteld' : 'niet nodig';
            if (d && d.Fase === 'downloaden') return mist ? 'nodig: ' + mist + ' stukjes ontbreken' : 'tot nu toe niet nodig (0 stukjes ontbreken)';
            return 'alleen als er stukjes ontbreken';
        }
        return i === 2 && i === nu ? meting(d) : '';
    }

    function meting(d) {
        if (!d || !d.Totaal) return '';
        var delen = [gb(d.Gedaan) + ' / ' + gb(d.Totaal)], s = rest(d);
        if (d.Snelheid) delen.push(Math.round(d.Snelheid / 1048576) + ' MB/s');
        if (s) delen.push('nog ' + (s >= 60 ? Math.floor(s / 60) + ' min ' + (s % 60) + ' s' : s + ' s'));
        return delen.join(' · ');
    }

    function toon(s) {
        if (!scherm) scherm = bouw();
        var poster = s.film ? ApiClient.getUrl('Items/' + s.film + '/Images/Primary', { maxHeight: 900 }) : null;
        scherm.poster.style.display = poster ? '' : 'none';
        if (poster && scherm.poster.getAttribute('src') !== poster) {
            scherm.poster.src = poster;
            scherm.waas.style.backgroundImage = 'url("' + poster + '")';
        }
        scherm.titel.textContent = s.titel || '';
        scherm.kop.textContent = s.Mislukt ? 'Helaas…' : s.Klaar ? 'De film start' : 'Wordt voorbereid…';
        var d = s.Detail, fase = d && d.Fase === 'wachten' ? 'downloaden' : d && d.Fase;
        var nu = s.Klaar ? 3 : STAPPEN.map(function (x) { return x[0]; }).indexOf(fase);
        scherm.reden.textContent = d && !s.Klaar ? GECOMPRIMEERD : '';
        scherm.slot.textContent = s.Wachtwoord && !s.Klaar ? WACHTWOORD : '';
        scherm.stappen.textContent = '';
        if (nu < 0) { scherm.stappen.appendChild(el('p', '', s.Regel)); return; }
        STAPPEN.forEach(function (stap, i) {
            var kleur = i < nu ? '#4ade80' : i === nu ? '#f59e0b' : '#6b7280';
            var rij = el('div', 'margin:.45em 0;color:' + kleur, (i < nu ? '✔ ' : i === nu ? '● ' : '○ ') + stap[1]);
            var erbij = uitleg(i, nu, d);
            if (erbij) rij.appendChild(el('span', 'color:#d1d5db', ' — ' + erbij));
            if (i === nu && d && d.Totaal) {
                var balk = el('div', 'height:8px;border-radius:4px;background:#334155;margin-top:.4em');
                balk.appendChild(el('div', 'height:100%;border-radius:4px;background:#f59e0b;width:' + Math.min(100, 100 * d.Gedaan / d.Totaal) + '%'));
                rij.appendChild(balk);
            }
            scherm.stappen.appendChild(rij);
        });
    }

    function youtube() {
        if (window.YT && window.YT.Player) return Promise.resolve();
        return new Promise(function (klaar, fout) {
            var eerder = window.onYouTubeIframeAPIReady;
            window.onYouTubeIframeAPIReady = function () { if (eerder) eerder(); klaar(); };
            var s = document.createElement('script');
            s.src = 'https://www.youtube.com/iframe_api';
            s.onerror = fout;
            document.head.appendChild(s);
        });
    }

    function trailer() {
        if (speler) { try { speler.destroy(); } catch (e) { } speler = null; }
        if (!scherm) return;
        scherm.trailer.textContent = '';
        var t = trailers && trailers[nr];
        if (!t) return;
        var lijst = gezien().filter(function (x) { return x !== t.Youtube; });
        lijst.push(t.Youtube);
        try { localStorage.setItem(SLEUTEL, JSON.stringify(lijst)); } catch (e) { }
        var balk = el('div', 'display:flex;justify-content:space-between;align-items:center;margin-bottom:.4em');
        balk.appendChild(el('span', '', t.Titel + ' · ' + t.Soort));
        var knop = el('button', 'background:none;border:1px solid #fff;color:#fff;border-radius:4px;padding:.4em 1em;cursor:pointer', 'Naar de film');
        knop.onclick = function () { nr = trailers.length; trailer(); };
        balk.appendChild(knop);
        var kader = el('div', 'aspect-ratio:16/9;max-height:52vh;width:100%;background:#000'), plek = el('div');
        kader.appendChild(plek);
        scherm.trailer.appendChild(balk); scherm.trailer.appendChild(kader);
        youtube().then(function () {
            if (!plek.isConnected) return;
            speler = new YT.Player(plek, {
                host: 'https://www.youtube-nocookie.com', videoId: t.Youtube, width: '100%', height: '100%',
                playerVars: { autoplay: 1, rel: 0, playsinline: 1 },
                events: { onStateChange: function (e) { if (e.data === YT.PlayerState.ENDED) { nr++; trailer(); } } }
            });
        }).catch(function () { nr = trailers.length; trailer(); });
    }

    // Film klaar: trailer stoppen en niet op het einde van de wachtvideo wachten.
    function naarDeFilm(sessie) {
        nr = trailers ? trailers.length : 0;
        trailer();
        if (gesprongen === intro) return;
        gesprongen = intro;
        ApiClient.sendPlayStateCommand(sessie, 'NextTrack');
    }

    function kijk() {
        if (bezig || !window.ApiClient || !ApiClient.accessToken() || (!intro && location.hash.indexOf('video') < 0)) return;
        bezig = true;
        ApiClient.getSessions({ deviceId: ApiClient.deviceId() }).then(function (sessies) {
            var item = sessies[0] && sessies[0].NowPlayingItem;
            if (!item || item.Name !== 'Wordt voorbereid' || location.hash.indexOf('video') < 0) { weg(); return null; }
            if (intro !== item.Id) { weg(); intro = item.Id; trailers = null; nr = 0; gevraagd = false; getipt = false; toon({ Regel: LADEN }); }
            var id = intro;
            return api('Wacht/' + id).then(function (s) {
                if (intro !== id) return;
                toon(s);
                if (s.Klaar) { naarDeFilm(sessies[0].Id); return; }
                if (!getipt && !s.Mislukt && rest(s.Detail) >= 120) {
                    getipt = true;
                    var doel = scherm;
                    api('Wacht/' + id + '/tips').then(function (t) {
                        if (intro === id) window.nzbTips(doel.tips, t, function () { return doel.trailer.childNodes.length > 0; });
                    });
                }
                // Een trailer alleen als het nog minstens twee minuten duurt.
                if (!gevraagd && !s.Mislukt && rest(s.Detail) >= 120) {
                    gevraagd = true;
                    api('Wacht/' + id + '/trailers?gezien=' + encodeURIComponent(gezien().join(','))).then(function (t) {
                        if (intro === id && gesprongen !== id) { trailers = t; trailer(); }
                    });
                }
            });
        }).catch(function () { }).then(function () { bezig = false; });
    }

    setInterval(kijk, 1500);
    // Escape haalt het scherm weg, zodat de speler weer te bedienen is.
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && scherm) { scherm.root.style.display = 'none'; } });
})();
