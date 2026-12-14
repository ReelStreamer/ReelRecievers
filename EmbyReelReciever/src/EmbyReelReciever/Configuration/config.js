define(['baseView', 'emby-input', 'emby-button', 'emby-select', 'emby-checkbox'], function (BaseView) {
    'use strict';
    var ID = '5b0e6c1a-2f4d-4c8e-9a51-7d3f2b9c8e14';
    var VELDEN = ['ServerUrl', 'ApiSleutel', 'Gebruiker', 'Wachtwoord', 'Filmmap', 'Seriemap', 'MaxFilms', 'EmbyAdres'];

    function View(view) {
        BaseView.apply(this, arguments);
        var el = function (naam) { return view.querySelector('.' + naam); };
        var meld = function (tekst) { el('status').textContent = tekst; };
        var url = function (pad, q) { return ApiClient.getUrl('EmbyReelReciever/' + pad, q); };
        var fout = function (r) {
            if (r && r.json) { r.json().then(function (j) { meld(j.Melding || 'Mislukt.'); }, function () { meld('Mislukt.'); }); }
            else { meld('Mislukt.'); }
        };
        var vraag = function (opties) { opties.dataType = 'json'; return ApiClient.ajax(opties); };

        function kaart(film, soort) {
            var div = document.createElement('div');
            var img = document.createElement('img');
            img.style.cssText = 'width:100%;aspect-ratio:2/3;object-fit:cover';
            img.alt = '';
            img.src = url('Poster', { Id: film.MessageId, api_key: ApiClient.accessToken() });
            var titel = document.createElement('div');
            titel.textContent = (film.Naam || film.Titel) + (film.Jaar ? ' (' + film.Jaar + ')' : '');
            var info = document.createElement('div');
            info.className = 'fieldDescription';
            info.textContent = (film.Grootte / 1073741824).toFixed(1) + ' GB, ' + film.Versies + ' versie(s)';
            var knop = document.createElement('button');
            knop.type = 'button';
            knop.className = 'raised emby-button';
            knop.textContent = 'Toevoegen';
            var voegToe = function () {
                vraag({ type: 'POST', url: url('Add'), contentType: 'application/json',
                    data: JSON.stringify({ MessageId: film.MessageId, Titel: film.Titel, Soort: soort }) })
                    .then(function (r) {
                        meld(r.Melding);
                        // Gecomprimeerde release: blijven vragen tot de download klaar is, zolang de pagina open is.
                        if (!r.Klaar && view.offsetParent) { setTimeout(voegToe, 3000); }
                        else { knop.disabled = false; }
                    }, function (r) { knop.disabled = false; fout(r); });
            };
            knop.addEventListener('click', function () { knop.disabled = true; meld('Bezig met toevoegen...'); voegToe(); });
            div.append(img, titel, info, knop);
            return div;
        }

        el('instellingen').addEventListener('submit', function (e) {
            e.preventDefault();
            ApiClient.getPluginConfiguration(ID).then(function (c) {
                VELDEN.forEach(function (v) { c[v] = el(v).value; });
                c.MaxFilms = parseInt(el('MaxFilms').value, 10) || 0;
                c.AlleFilms = el('AlleFilms').checked;
                return ApiClient.updatePluginConfiguration(ID, c);
            }).then(function () { return vraag({ type: 'GET', url: url('Test') }); })
                .then(function (r) { meld(r.Melding); }, fout);
        });
        el('zoekForm').addEventListener('submit', function (e) {
            e.preventDefault();
            var soort = el('soort').value;
            meld('Zoeken...');
            vraag({ type: 'GET', url: url('Search', { Q: el('zoek').value, Soort: soort }) }).then(function (r) {
                el('resultaten').replaceChildren.apply(el('resultaten'), r.Films.map(function (f) { return kaart(f, soort); }));
                meld(r.Totaal + ' gevonden, ' + r.Films.length + ' getoond.');
            }, fout);
        });
        this.laad = function () {
            ApiClient.getPluginConfiguration(ID).then(function (c) {
                VELDEN.forEach(function (v) { el(v).value = c[v] === undefined ? '' : c[v]; });
                el('AlleFilms').checked = !!c.AlleFilms;
            });
        };
    }

    Object.assign(View.prototype, BaseView.prototype);
    View.prototype.onResume = function () {
        BaseView.prototype.onResume.apply(this, arguments);
        this.laad();
    };
    return View;
});
