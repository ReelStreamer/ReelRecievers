// Bioscooptips onder de voortgang: elke tien seconden een andere film, met poster en beschrijving.
window.nzbTips = function (plek, lijst, verborgen) {
    'use strict';
    var nr = 0;
    function el(tag, stijl, tekst) {
        var e = document.createElement(tag);
        e.style.cssText = stijl;
        if (tekst) e.textContent = tekst;
        return e;
    }

    function teken() {
        var t = lijst[nr % lijst.length];
        var rij = el('div', 'display:flex;gap:1.5vw;margin-top:1.5em;border-top:1px solid #334155;padding-top:1.2em');
        if (t.poster) {
            var p = el('img', 'height:30vh;border-radius:6px');
            p.src = 'data:image/jpeg;base64,' + t.poster;
            rij.appendChild(p);
        }
        var tekst = el('div', 'min-width:0');
        tekst.appendChild(el('div', 'color:#f59e0b;font-size:.85em', t.soort));
        tekst.appendChild(el('div', 'font-size:1.3em;margin:.2em 0 .5em', t.titel));
        tekst.appendChild(el('div', 'color:#d1d5db;font-size:.9em;display:-webkit-box;-webkit-line-clamp:6;-webkit-box-orient:vertical;overflow:hidden', t.beschrijving));
        rij.appendChild(tekst);
        plek.textContent = '';
        plek.appendChild(rij);
    }

    if (!lijst || !lijst.length) return;
    teken();
    var tel = 0;
    var klok = setInterval(function () {
        if (!plek.isConnected) { clearInterval(klok); return; }
        plek.style.display = verborgen() ? 'none' : '';
        if (++tel % 10 === 0) { nr++; teken(); }
    }, 1000);
};
