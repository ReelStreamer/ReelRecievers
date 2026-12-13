// Wachtscherm zoals de webplayer van NZBstreamer: poster, stappen en bij lange wachttijd een bioscooptrailer.
(function () {
    'use strict';
    var SLEUTEL = 'nzbstreamer.trailers.gezien';
    var STAPPEN = [['downloaden', 'Downloaden'], ['herstellen', 'Repareren'], ['uitpakken', 'Uitpakken'], ['afspelen', 'Afspelen']];
    var scherm, intro, trailers, nr, speler, gevraagd, bezig, gesprongen;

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
        return ApiClient.getJSON(ApiClient.getUrl('JellyfinNZBReciever/' + pad));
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
        var titel = el('h2', 'margin:0 0 .3em'), kop = el('h3', 'margin:0 0 .8em;color:#f59e0b'), trailer = el('div'), stappen = el('div');
        [titel, kop, trailer, stappen].forEach(function (x) { tekst.appendChild(x); });
        root.appendChild(waas); root.appendChild(poster); root.appendChild(tekst);
        document.body.appendChild(root);
        return { root: root, waas: waas, poster: poster, titel: titel, kop: kop, trailer: trailer, stappen: stappen };
    }

    function rest(d) {
        if (!d || !d.Totaal || !d.Snelheid) return null;
        return d.RestSeconden || Math.ceil((d.Totaal - d.Gedaan) / d.Snelheid);
    }

    function meting(d) {
        if (!d || !d.Totaal) return '';
        var gb = function (b) { return (b / 1073741824).toLocaleString('nl-NL', { maximumFractionDigits: 2 }) + ' GB'; };
        var delen = [gb(d.Gedaan) + ' / ' + gb(d.Totaal)], s = rest(d);
        if (d.Snelheid) delen.push(Math.round(d.Snelheid / 1048576) + ' MB/s');
        if (s) delen.push('nog ' + (s >= 60 ? Math.floor(s / 60) + ' min ' + (s % 60) + ' s' : s + ' s'));
        return delen.join(' · ');
    }

    function toon(s) {
        if (!scherm) scherm = bouw();
        var poster = ApiClient.getUrl('Items/' + s.film + '/Images/Primary', { maxHeight: 900 });
        if (scherm.poster.getAttribute('src') !== poster) {
            scherm.poster.src = poster;
            scherm.waas.style.backgroundImage = 'url("' + poster + '")';
        }
        scherm.titel.textContent = s.titel;
        scherm.kop.textContent = s.Mislukt ? 'Helaas…' : s.Klaar ? 'De film start' : 'Wordt voorbereid…';
        var d = s.Detail, fase = d && d.Fase === 'wachten' ? 'downloaden' : d && d.Fase;
        var nu = s.Klaar ? 3 : STAPPEN.map(function (x) { return x[0]; }).indexOf(fase);
        scherm.stappen.textContent = '';
        if (nu < 0) { scherm.stappen.appendChild(el('p', '', s.Regel)); return; }
        STAPPEN.forEach(function (stap, i) {
            var kleur = i < nu ? '#4ade80' : i === nu ? '#f59e0b' : '#6b7280';
            var rij = el('div', 'margin:.45em 0;color:' + kleur, (i < nu ? '✔ ' : i === nu ? '● ' : '○ ') + stap[1]);
            var erbij = i === nu && i < 3 ? meting(d) : i === 1 && i < nu && d && !d.Ontbrekend ? 'niet nodig' : '';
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
            if (intro !== item.Id) { weg(); intro = item.Id; trailers = null; nr = 0; gevraagd = false; }
            var id = intro;
            return api('Wacht/' + id).then(function (s) {
                if (intro !== id) return;
                toon(s);
                if (s.Klaar) { naarDeFilm(sessies[0].Id); return; }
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
