// Map where a Student Latag seller pins their spot.
// Uses the same picture, stall slots and saved pins as the Lagoon Map.
(function () {
    const map = document.getElementById('pinMap');
    if (!map) return;

    const stage = document.getElementById('pinMapStage');
    const layer = document.getElementById('pinMapPins');
    const tools = document.getElementById('pinMapTools');
    const readout = document.getElementById('coordReadout');
    const message = document.getElementById('pinMapMessage');
    const form = document.getElementById('pinMapForm');
    const inputX = document.getElementById('pinX');
    const inputY = document.getElementById('pinY');
    const save = document.getElementById('pinMapSave');

    const REFRESH_MS = 10000;
    const DRAG_PX = 5;
    const myId = Number(map.dataset.stallId);
    const limit = {
        minX: Number(map.dataset.minX), maxX: Number(map.dataset.maxX),
        minY: Number(map.dataset.minY), maxY: Number(map.dataset.maxY)
    };

    let mine = map.dataset.x ? { x: Number(map.dataset.x), y: Number(map.dataset.y) } : null;
    let livePins = [];
    let scale = 1, rotation = 0, panX = 0, panY = 0;
    let press = null;

    const clamp = (value, min, max) => Math.max(min, Math.min(max, value));

    // ---------- View ----------
    function applyView() {
        scale = clamp(scale, 1, 5);
        const roomX = map.clientWidth * (scale - 1) / 2;
        const roomY = map.clientHeight * (scale - 1) / 2;
        panX = clamp(panX, -roomX, roomX);
        panY = clamp(panY, -roomY, roomY);
        stage.style.setProperty('--map-rotate', rotation + 'deg');
        stage.style.setProperty('--pin-scale', Math.pow(scale, -0.6));
        stage.style.transform = `translate(${panX}px, ${panY}px) scale(${scale}) rotate(${rotation}deg)`;
    }

    // Screen position to percent of the map picture
    function toPercent(clientX, clientY) {
        const box = map.getBoundingClientRect();
        const dx = (clientX - box.left - box.width / 2 - panX) / scale;
        const dy = (clientY - box.top - box.height / 2 - panY) / scale;
        const angle = -rotation * Math.PI / 180;
        return {
            x: Math.round(((dx * Math.cos(angle) - dy * Math.sin(angle)) / stage.offsetWidth + 0.5) * 100),
            y: Math.round(((dx * Math.sin(angle) + dy * Math.cos(angle)) / stage.offsetHeight + 0.5) * 100)
        };
    }

    // ---------- Pins ----------
    function addPin(x, y, text, className, title) {
        const pin = document.createElement('span');
        pin.className = 'map-pin ' + className;
        pin.style.left = x + '%';
        pin.style.top = y + '%';
        pin.textContent = text;
        if (title) pin.title = title;
        layer.appendChild(pin);
    }

    function drawPins() {
        layer.replaceChildren();
        const stalls = new Map(livePins
            .filter(p => p.type === 'stall')
            .map(p => [Number(p.stallNumber), p.name]));

        window.lagoonStallSlots.forEach(function (slot) {
            if (slot.isNa) {
                addPin(slot.x, slot.y, '', 'is-na');
                return;
            }
            const name = stalls.get(Number(slot.code));
            addPin(slot.x, slot.y, slot.code, 'is-stall',
                `Stall #${slot.code}` + (name ? `: ${name}` : ''));
        });

        livePins
            .filter(p => p.type === 'latag' && p.id !== myId)
            .forEach(p => addPin(p.x, p.y, 'SL', 'is-latag', p.name));

        if (mine) addPin(mine.x, mine.y, 'SL', 'is-mine');
        readout.textContent = mine ? `X: ${mine.x}% · Y: ${mine.y}%` : 'Not pinned yet';
    }

    function placePin(event) {
        const taken = event.target.closest('.map-pin.is-stall, .map-pin.is-latag');
        if (taken) {
            message.textContent = `${taken.title} is already there. Choose a free spot, or zoom in for more space.`;
            return;
        }
        const spot = toPercent(event.clientX, event.clientY);
        if (spot.x < limit.minX || spot.x > limit.maxX || spot.y < limit.minY || spot.y > limit.maxY) {
            message.textContent = 'That spot is too close to the edge of the map. Choose a spot around the Lagoon.';
            return;
        }
        mine = spot;
        inputX.value = spot.x;
        inputY.value = spot.y;
        save.disabled = false;
        message.textContent = 'New spot selected. Click Update Map Pin to save it.';
        drawPins();
    }

    // Get stalls and other sellers' saved pins
    async function refreshPins() {
        if (document.hidden) return;
        try {
            const response = await fetch(map.dataset.pinsUrl, { cache: 'no-store' });
            if (!response.ok) throw new Error(response.status);
            livePins = await response.json();
            if (!press) drawPins();
        } catch {
            // Keep the last known pins and try again on the next refresh
        }
    }

    // ---------- Controls ----------
    tools.addEventListener('pointerdown', event => event.stopPropagation());
    tools.addEventListener('click', function (event) {
        const action = event.target.closest('[data-map]')?.dataset.map;
        if (action === 'in') scale += 0.5;
        if (action === 'out') scale -= 0.5;
        if (action === 'left') rotation -= 15;
        if (action === 'right') rotation += 15;
        if (action === 'reset') { scale = 1; rotation = panX = panY = 0; }
        applyView();
    });

    map.addEventListener('wheel', function (event) {
        event.preventDefault();
        scale += event.deltaY < 0 ? 0.25 : -0.25;
        applyView();
    }, { passive: false });

    map.addEventListener('pointerdown', function (event) {
        if (event.button !== 0 || press) return;
        press = { id: event.pointerId, x: event.clientX, y: event.clientY, panX, panY, moved: false };
    });

    map.addEventListener('pointermove', function (event) {
        if (!press || event.pointerId !== press.id) return;
        const dx = event.clientX - press.x;
        const dy = event.clientY - press.y;
        if (!press.moved) {
            if (Math.hypot(dx, dy) < DRAG_PX) return;
            press.moved = true;
            map.setPointerCapture(event.pointerId);
            map.classList.add('is-dragging');
        }
        panX = press.panX + dx;
        panY = press.panY + dy;
        applyView();
    });

    function endPress(event) {
        if (!press || event.pointerId !== press.id) return;
        const clicked = !press.moved && event.type === 'pointerup';
        press = null;
        map.classList.remove('is-dragging');
        if (clicked) placePin(event);
    }
    map.addEventListener('pointerup', endPress);
    map.addEventListener('pointercancel', endPress);
    map.addEventListener('pointerleave', function (event) {
        if (press && !press.moved) endPress(event);
    });

    // Open this tab again after saving
    form.addEventListener('submit', () => sessionStorage.setItem('lagilapPictureTab', '1'));

    applyView();
    drawPins();
    refreshPins();
    setInterval(refreshPins, REFRESH_MS);
    document.addEventListener('visibilitychange', refreshPins);
})();
