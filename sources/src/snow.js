/* -*- coding: utf-8 -*- */
/*
 * Падающий снег поверх любой страницы форума.
 *
 * Как работает:
 *   - canvas на весь экран (fixed), pointer-events: none — клики проходят;
 *   - снежинки падают сверху вниз, слегка покачиваясь по горизонтали
 *     ("ветер"); выйдя за нижний край экрана, они появляются заново
 *     сверху, за краем видимой области;
 *   - состояние (вкл/выкл) хранится в localStorage, поэтому выбор
 *     пользователя сохраняется между страницами и перезагрузками;
 *   - кнопка «Снежок: Вкл/Выкл» обновляет подпись и aria-состояние.
 */
(function () {
    "use strict";

    const STORAGE_KEY = "forum.snow.enabled";
    const BUTTON_ID = "snow-toggle";
    const OVERLAY_ID = "snow-overlay";
    const FLAKE_COUNT = 90;

    const DEFAULT_ENABLED = true;

    let canvas = null;
    let context = null;
    let flakes = [];
    let animationId = null;
    let button = null;
    let listenerAttached = false;
    let resizeAttached = false;
    let lastTime = 0;

    function readStoredState() {
        try {
            const stored = window.localStorage.getItem(STORAGE_KEY);

            /*
             * Явный выбор пользователя всегда уважается.
             * Если записи ещё нет — снег включён по умолчанию.
             */
            if (stored === "1") {
                return true;
            }

            if (stored === "0") {
                return false;
            }

            return DEFAULT_ENABLED;
        } catch (error) {
            return DEFAULT_ENABLED;
        }
    }

    function storeState(enabled) {
        try {
            window.localStorage.setItem(STORAGE_KEY, enabled ? "1" : "0");
        } catch (error) {
            /* приватный режим браузера — просто не запоминаем */
        }
    }

    function randomBetween(min, max) {
        return min + Math.random() * (max - min);
    }

    function createFlake(width, spawnAnywhere) {
        return {
            x: randomBetween(0, width),
            /*
             * spawnAnywhere = true  — снежинка появляется сразу в любой точке
             *                         экрана (при включении снега);
             * spawnAnywhere = false — снежинка появляется сверху, за краем
             *                         экрана (после выхода за нижний край).
             */
            y: spawnAnywhere
                ? randomBetween(-40, window.innerHeight)
                : randomBetween(-window.innerHeight, -10),
            radius: randomBetween(1.2, 3.4),
            speed: randomBetween(0.9, 2.6),
            drift: randomBetween(-0.35, 0.35),
            phase: randomBetween(0, Math.PI * 2),
            sway: randomBetween(0.2, 0.9),
            opacity: randomBetween(0.45, 0.95),
        };
    }

    function resize() {
        if (!canvas) {
            return;
        }

        const ratio = window.devicePixelRatio || 1;

        canvas.width = Math.floor(window.innerWidth * ratio);
        canvas.height = Math.floor(window.innerHeight * ratio);
        canvas.style.width = window.innerWidth + "px";
        canvas.style.height = window.innerHeight + "px";

        context.setTransform(ratio, 0, 0, ratio, 0, 0);

        flakes = [];

        const count = Math.min(
            FLAKE_COUNT,
            Math.max(30, Math.floor(window.innerWidth / 14))
        );

        for (let index = 0; index < count; index += 1) {
            flakes.push(createFlake(window.innerWidth, true));
        }
    }

    function draw(time) {
        const delta = lastTime ? Math.min((time - lastTime) / 16.67, 3) : 1;

        lastTime = time;

        context.clearRect(0, 0, window.innerWidth, window.innerHeight);

        for (let index = 0; index < flakes.length; index += 1) {
            const flake = flakes[index];

            flake.y += flake.speed * delta;
            flake.phase += 0.01 * delta;
            flake.x += (flake.drift + Math.sin(flake.phase) * flake.sway) * delta;

            if (flake.x < -10) {
                flake.x = window.innerWidth + 10;
            } else if (flake.x > window.innerWidth + 10) {
                flake.x = -10;
            }

            if (flake.y > window.innerHeight + 10) {
                const fresh = createFlake(window.innerWidth, false);
                fresh.y = -10;
                flakes[index] = fresh;
                continue;
            }

            context.beginPath();
            context.fillStyle = "rgba(255, 255, 255, " + flake.opacity + ")";
            context.arc(flake.x, flake.y, flake.radius, 0, Math.PI * 2);
            context.fill();
        }

        animationId = window.requestAnimationFrame(draw);
    }

    function start() {
        if (animationId !== null) {
            return;
        }

        if (!canvas) {
            canvas = document.createElement("canvas");
            canvas.id = OVERLAY_ID;
            canvas.className = "snow-overlay";
            canvas.setAttribute("aria-hidden", "true");
            document.body.appendChild(canvas);
            context = canvas.getContext("2d");
        }

        resize();
        lastTime = 0;
        animationId = window.requestAnimationFrame(draw);
    }

    function stop() {
        if (animationId === null) {
            return;
        }

        window.cancelAnimationFrame(animationId);
        animationId = null;

        if (context && canvas) {
            context.clearRect(0, 0, window.innerWidth, window.innerHeight);
        }
    }

    function updateButton(enabled) {
        if (!button) {
            return;
        }

        button.classList.toggle("is-on", enabled);
        button.setAttribute("aria-pressed", enabled ? "true" : "false");
        button.setAttribute(
            "title",
            enabled ? "Выключить снег" : "Включить снег"
        );

        const label = button.querySelector(".snow-toggle-label");

        if (label) {
            label.textContent = enabled ? "Снежок: Вкл" : "Снежок: Выкл";
        }
    }

    function apply(enabled, persist) {
        if (enabled) {
            /* start() создаёт canvas, поэтому ищем элемент после вызова. */
            start();
        } else {
            stop();
        }

        const overlay = document.getElementById(OVERLAY_ID);

        if (overlay) {
            overlay.classList.toggle("is-active", enabled);
        }

        updateButton(enabled);

        if (persist) {
            storeState(enabled);
        }
    }

    function init() {
        if (!button) {
            button = document.getElementById(BUTTON_ID);
        }

        if (button && !listenerAttached) {
            listenerAttached = true;

            button.addEventListener("click", function () {
                const active = button.getAttribute("aria-pressed") === "true";
                apply(!active, true);
            });
        }

        if (!resizeAttached) {
            resizeAttached = true;

            window.addEventListener("resize", function () {
                if (animationId !== null) {
                    resize();
                }
            });
        }

        apply(readStoredState(), false);
    }

    /*
     * Скрипт подключается в конце body, поэтому кнопка уже в DOM.
     * Но на всякий случай инициализация выполняется сразу, а если
     * документ ещё не разобран — дополнительно по DOMContentLoaded.
     */
    init();

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    }
})();
