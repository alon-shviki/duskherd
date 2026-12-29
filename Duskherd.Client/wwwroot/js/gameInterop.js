// Canvas rendering and input. The world is 800x800 logical units.
(() => {
    const SIZE = 800, TAU = Math.PI * 2;
    // order of GameEventType
    const EV = { delivered: 0, eaten: 1, webbed: 2, freed: 3, flared: 4, flowerMoved: 5, nightStarted: 6 };
    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;

    let canvas, ctx, back, playing = false;
    let light = 140, sparks = [], texts = [], rings = [], banner = null, last = 0;

    // ── input ──
    const keys = new Set();
    const held = { target: null, targetId: null, shutter: null };
    let flare = false, pause = false, lost = false;

    const release = () => { keys.clear(); held.target = held.targetId = held.shutter = null; flare = false; };

    function readInput() {
        const k = (a, b) => keys.has(a) || keys.has(b) ? 1 : 0;
        const t = held.target;
        const input = [
            k('KeyD', 'ArrowRight') - k('KeyA', 'ArrowLeft'),
            k('KeyS', 'ArrowDown') - k('KeyW', 'ArrowUp'),
            t ? 1 : 0, t ? t.x : 0, t ? t.y : 0,
            flare ? 1 : 0,
            held.shutter !== null || k('ShiftLeft', 'ShiftRight') ? 1 : 0,
            pause ? 1 : 0, lost ? 1 : 0,
        ];
        flare = pause = lost = false;
        return input;
    }

    function world(e) {
        const r = canvas.getBoundingClientRect();
        return { x: (e.clientX - r.left) / r.width * SIZE, y: (e.clientY - r.top) / r.height * SIZE };
    }

    function initInput() {
        addEventListener('keydown', e => {
            if (e.code === 'KeyP' || e.code === 'Escape') { if (!e.repeat) pause = true; return; }
            const screen = document.querySelector('.screen');
            if (screen) { // menus: up/down move focus, everything else stays native
                if (e.code === 'ArrowUp' || e.code === 'ArrowDown') {
                    const b = [...screen.querySelectorAll('button')];
                    const i = b.indexOf(document.activeElement), d = e.code === 'ArrowDown' ? 1 : -1;
                    b[i < 0 ? 0 : (i + d + b.length) % b.length]?.focus();
                    e.preventDefault();
                } else if (e.repeat && (e.code === 'Space' || e.code === 'Enter')) e.preventDefault();
                return;
            }
            keys.add(e.code);
            if (e.code === 'Space') { if (!e.repeat) flare = true; e.preventDefault(); }
            if (e.code.startsWith('Arrow')) e.preventDefault();
        });
        addEventListener('keyup', e => {
            keys.delete(e.code);
            if (e.code === 'Space' && playing) e.preventDefault(); // must not click a focused button
        });

        addEventListener('pointerdown', e => {
            if (!playing || e.button !== 0) return;
            const act = e.target.closest('[data-act]');
            if (act) {
                if (act.dataset.act === 'flare') flare = true;
                else held.shutter = e.pointerId;
                e.preventDefault();
            } else if (e.target === canvas && held.targetId === null) {
                held.targetId = e.pointerId;
                held.target = world(e);
                canvas.setPointerCapture(e.pointerId);
                e.preventDefault();
            }
        });
        addEventListener('pointermove', e => { if (e.pointerId === held.targetId) held.target = world(e); });
        const up = e => {
            if (e.pointerId === held.targetId) held.target = held.targetId = null;
            if (e.pointerId === held.shutter) held.shutter = null;
        };
        addEventListener('pointerup', up);
        addEventListener('pointercancel', up);
        // Enter on a focused on-screen button (detail 0 = not from a pointer)
        addEventListener('click', e => {
            const act = e.detail === 0 && e.target.closest('[data-act]');
            if (!act) return;
            if (act.dataset.act === 'flare') flare = true;
            else held.shutter = held.shutter === null ? -1 : null;
        });
        addEventListener('contextmenu', e => { if (playing) e.preventDefault(); });

        const blur = () => { release(); lost = true; };
        addEventListener('blur', blur);
        document.addEventListener('visibilitychange', () => { if (document.hidden) blur(); });
    }

    // ── drawing ──
    function fit() {
        const stage = canvas.parentElement;
        const side = Math.floor(Math.min(stage.clientWidth, stage.clientHeight));
        canvas.style.width = canvas.style.height = side + 'px';
        canvas.width = canvas.height = Math.round(side * (devicePixelRatio || 1));
        ctx.setTransform(canvas.width / SIZE, 0, 0, canvas.width / SIZE, 0, 0);
        if (lastFrame) render(lastFrame, 0); // resizing clears the canvas, also while paused
    }

    function meadow() {
        const c = document.createElement('canvas');
        c.width = c.height = SIZE;
        const g = c.getContext('2d');
        const sky = g.createLinearGradient(0, 0, 0, SIZE);
        sky.addColorStop(0, '#131a3a');
        sky.addColorStop(1, '#0d2028');
        g.fillStyle = sky;
        g.fillRect(0, 0, SIZE, SIZE);
        g.strokeStyle = '#2c4c4a';
        g.lineWidth = 2;
        for (let i = 0; i < 260; i++) {
            const x = Math.random() * SIZE, y = Math.random() * SIZE;
            g.beginPath();
            g.moveTo(x - 4, y - 7); g.lineTo(x, y); g.lineTo(x + 1, y - 10);
            g.moveTo(x, y); g.lineTo(x + 5, y - 6);
            g.stroke();
        }
        return c;
    }

    function disc(x, y, r, color) {
        ctx.fillStyle = color;
        ctx.beginPath();
        ctx.arc(x, y, r, 0, TAU);
        ctx.fill();
    }

    function glow(x, y, r, inner, outer) {
        const g = ctx.createRadialGradient(x, y, 0, x, y, r);
        g.addColorStop(0, inner);
        g.addColorStop(1, outer);
        disc(x, y, r, g);
    }

    function web(x, y, r) {
        ctx.strokeStyle = 'rgba(210, 220, 255, 0.45)';
        ctx.lineWidth = 1.2;
        ctx.beginPath();
        for (let i = 0; i < 8; i++) {
            ctx.moveTo(x, y);
            ctx.lineTo(x + Math.cos(i * TAU / 8) * r, y + Math.sin(i * TAU / 8) * r);
        }
        for (const s of [0.4, 0.7, 1]) {
            for (let i = 0; i <= 8; i++) ctx[i ? 'lineTo' : 'moveTo'](x + Math.cos(i * TAU / 8) * r * s, y + Math.sin(i * TAU / 8) * r * s);
        }
        ctx.stroke();
    }

    function flower(x, y, t) {
        glow(x, y, 80, 'rgba(190, 165, 255, 0.45)', 'rgba(190, 165, 255, 0)');
        ctx.save();
        ctx.translate(x, y);
        ctx.rotate(calm ? 0 : t * 0.2);
        ctx.fillStyle = '#d9ccff';
        for (let i = 0; i < 8; i++) {
            ctx.rotate(TAU / 8);
            ctx.beginPath();
            ctx.ellipse(22, 0, 24, 9, 0, 0, TAU);
            ctx.fill();
        }
        disc(0, 0, 13, '#fff2b8');
        ctx.restore();
        ctx.strokeStyle = 'rgba(217, 204, 255, 0.4)'; // delivery radius
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.arc(x, y, 50, 0, TAU);
        ctx.stroke();
    }

    function moth(x, y, vx, vy, state, t, i) {
        const flap = state === 2 || calm ? 0.8 : 0.55 + 0.45 * Math.abs(Math.sin(t * 16 + i));
        ctx.save();
        ctx.translate(x, y);
        if (vx || vy) ctx.rotate(Math.atan2(vy, vx) + Math.PI / 2);
        ctx.fillStyle = state === 1 ? '#ffe9b0' : '#aab4dd';
        ctx.beginPath();
        ctx.ellipse(-4.5 * flap, 0, 5 * flap, 6, -0.4, 0, TAU);
        ctx.ellipse(4.5 * flap, 0, 5 * flap, 6, 0.4, 0, TAU);
        ctx.fill();
        ctx.fillStyle = '#5b4a3a';
        ctx.fillRect(-1, -5, 2, 10);
        ctx.restore();
        if (state === 2) web(x, y, 11);
    }

    function bat(x, y, vx, fleeing, t, i) {
        const lift = calm ? -4 : Math.sin(t * 11 + i * 2) * 8;
        ctx.save();
        ctx.translate(x, y);
        ctx.fillStyle = fleeing ? '#8d7fb0' : '#2a1638';
        ctx.strokeStyle = '#b58be0';
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.moveTo(0, -5);
        for (const s of [1, -1]) {
            ctx.quadraticCurveTo(s * 12, -12 + lift, s * 24, -4 + lift);
            ctx.quadraticCurveTo(s * 17, 0 + lift / 2, s * 14, 5 + lift / 2);
            ctx.quadraticCurveTo(s * 8, 1, 0, 8);
            if (s === 1) ctx.moveTo(0, -5);
        }
        ctx.fill();
        ctx.stroke();
        const look = Math.sign(vx) * 1.5;
        disc(look - 3, -2, 1.8, '#ff6b6b');
        disc(look + 3, -2, 1.8, '#ff6b6b');
        ctx.restore();
    }

    function burst(x, y, color, n) {
        if (calm) return;
        for (let i = 0; i < n; i++) {
            const a = Math.random() * TAU, v = 30 + Math.random() * 110;
            sparks.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, life: 0.6, color });
        }
    }

    function onEvent(type, x, y, amount) {
        const say = (s, color) => texts.push({ x, y, s, color, life: 1 });
        if (type === EV.delivered) { say('+' + amount, '#ffe9b0'); burst(x, y, '#d9ccff', 8); }
        if (type === EV.eaten) { say('eaten', '#ff8f8f'); burst(x, y, '#ff6b6b', 10); }
        if (type === EV.webbed) burst(x, y, '#d2dcff', 5);
        if (type === EV.freed) burst(x, y, '#ffffff', 8);
        if (type === EV.flared) rings.push({ x, y, life: 0.5 });
        if (type === EV.flowerMoved) burst(x, y, '#d9ccff', 24);
        if (type === EV.nightStarted) banner = { s: 'Night ' + amount, life: 2 };
    }

    let lastFrame = null;

    // layout mirrors Game.Present(): header(10), moths(5), bats(4), webs(3), events(4)
    function render(f, dt) {
        const [lx, ly, radius, oil, fx, fy, moths, bats, webs, events] = f;
        const t = performance.now() / 1000;
        const mothAt = 10, batAt = mothAt + moths * 5, webAt = batAt + bats * 4, evAt = webAt + webs * 3;
        if (dt) for (let i = 0, p = evAt; i < events; i++, p += 4) onEvent(f[p], f[p + 1], f[p + 2], f[p + 3]);
        light += (radius - light) * Math.min(1, dt * 14);

        ctx.drawImage(back, 0, 0);
        for (let i = 0, p = webAt; i < webs; i++, p += 3) web(f[p], f[p + 1], f[p + 2]);
        flower(fx, fy, t);
        for (let i = 0, p = mothAt; i < moths; i++, p += 5) moth(f[p], f[p + 1], f[p + 2], f[p + 3], f[p + 4], t, i);
        for (let i = 0, p = batAt; i < bats; i++, p += 4) bat(f[p], f[p + 1], f[p + 2], f[p + 3], t, i);

        // darkness outside the light; things stay faintly visible
        const dark = ctx.createRadialGradient(lx, ly, light * 0.7, lx, ly, light * 1.5 + 40);
        dark.addColorStop(0, 'rgba(4, 5, 16, 0)');
        dark.addColorStop(1, 'rgba(4, 5, 16, 0.62)');
        ctx.fillStyle = dark;
        ctx.fillRect(0, 0, SIZE, SIZE);

        if (light > 1) {
            const flicker = calm ? 1 : 1 + Math.sin(t * 13) * 0.015 + Math.sin(t * 7.3) * 0.015;
            const warmth = 0.12 + 0.2 * Math.min(1, oil / 50); // dims as the oil runs low
            ctx.globalCompositeOperation = 'lighter';
            glow(lx, ly, light * flicker, `rgba(255, 180, 70, ${warmth})`, 'rgba(255, 150, 40, 0.02)');
            ctx.globalCompositeOperation = 'source-over';
            ctx.strokeStyle = 'rgba(255, 196, 92, 0.35)';
            ctx.lineWidth = 1.5;
            ctx.beginPath();
            ctx.arc(lx, ly, light, 0, TAU);
            ctx.stroke();
        }
        disc(lx, ly, 10, radius > 0 ? '#ffd47a' : '#4a4152');
        ctx.strokeStyle = '#c9a46a';
        ctx.lineWidth = 2.5;
        ctx.strokeRect(lx - 7, ly - 9, 14, 18);
        ctx.beginPath();
        ctx.arc(lx, ly - 10, 6, Math.PI, 0);
        ctx.stroke();

        sparks = sparks.filter(s => (s.life -= dt) > 0);
        for (const s of sparks) {
            s.x += s.vx * dt; s.y += s.vy * dt;
            ctx.globalAlpha = Math.min(1, s.life * 2);
            disc(s.x, s.y, 2.5, s.color);
        }
        rings = rings.filter(r => (r.life -= dt) > 0);
        for (const r of rings) {
            ctx.globalAlpha = r.life * 2;
            ctx.strokeStyle = '#ffe9b0';
            ctx.lineWidth = 5;
            ctx.beginPath();
            ctx.arc(r.x, r.y, 300 * (1 - r.life * 2), 0, TAU);
            ctx.stroke();
        }
        ctx.textAlign = 'center';
        ctx.font = 'bold 22px system-ui, sans-serif';
        texts = texts.filter(x => (x.life -= dt) > 0);
        for (const x of texts) {
            ctx.globalAlpha = Math.min(1, x.life * 2);
            ctx.fillStyle = x.color;
            ctx.fillText(x.s, x.x, x.y - (1 - x.life) * 36);
        }
        if (banner && (banner.life -= dt) > 0) {
            ctx.globalAlpha = Math.min(1, banner.life);
            ctx.fillStyle = '#ece9ff';
            ctx.font = 'bold 54px Georgia, serif';
            ctx.fillText(banner.s, SIZE / 2, 150);
        }
        ctx.globalAlpha = 1;
    }

    window.gameInterop = {
        start(dotnet) {
            canvas = document.getElementById('view');
            ctx = canvas.getContext('2d');
            back = meadow();
            new ResizeObserver(fit).observe(canvas.parentElement);
            initInput();
            // skip a frame while C# is still busy with the previous one
            let busy = false;
            requestAnimationFrame(async function tick(ts) {
                requestAnimationFrame(tick);
                if (busy) return;
                busy = true;
                try { await dotnet.invokeMethodAsync('Tick', ts, readInput()); }
                finally { busy = false; }
            });
        },
        draw(f) {
            const now = performance.now();
            const dt = Math.min(0.05, (now - last) / 1000);
            last = now;
            lastFrame = f;
            render(f, dt);
        },
        reset() { sparks = []; texts = []; rings = []; banner = null; light = 140; },
        setPlaying(on) { playing = on; release(); pause = lost = false; },
        focusScreen() { setTimeout(() => document.querySelector('.screen [data-focus]')?.focus({ preventScroll: true }), 0); },
    };
})();
