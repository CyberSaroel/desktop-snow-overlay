/*
 * Проверка автономной страницы src/base-snow.html + src/snow.js через jsdom.
 * Запуск: node C:\Users\Saro\Downloads\snow-fx\verify_snow.js
 */
const fs = require("fs");
const path = require("path");
const { JSDOM, VirtualConsole } = require("C:\\Users\\Saro\\Downloads\\forum\\_jsdom_test\\node_modules\\jsdom");

const SRC = path.join(__dirname, "src");
const html = fs.readFileSync(path.join(SRC, "base-snow.html"), "utf8");
const js = fs.readFileSync(path.join(SRC, "snow.js"), "utf8");

const errors = [];
const virtualConsole = new VirtualConsole();
virtualConsole.on("jsdomError", (e) => errors.push("jsdomError: " + e.message));
virtualConsole.on("error", (e) => errors.push("error: " + e));

const dom = new JSDOM(html, {
    runScripts: "outside-only",
    url: "http://localhost/",
    pretendToBeVisual: true,
    virtualConsole,
});

const { window } = dom;

// Рисование в jsdom не поддерживается — подменяем контекст заглушкой.
window.HTMLCanvasElement.prototype.getContext = function () {
    const ctx = {
        cleared: 0,
        arcs: 0,
        setTransform() {},
        clearRect() { this.cleared += 1; },
        beginPath() {},
        arc() { this.arcs += 1; },
        fill() {},
        save() {}, restore() {}, translate() {}, scale() {}, rotate() {},
        fillStyle: "",
    };
    window.__ctx = ctx;
    return ctx;
};

window.requestAnimationFrame = function (cb) {
    window.__raf = cb;
    return 1;
};
window.cancelAnimationFrame = function () { window.__raf = null; };

// Скрипт страницы подключается как defer — выполняем вручную после DOM.
try {
    window.eval(js);
} catch (e) {
    errors.push("eval: " + e.stack);
}

function check(name, cond, extra) {
    console.log((cond ? "OK   " : "FAIL ") + name + (extra ? "  [" + extra + "]" : ""));
    if (!cond) process.exitCode = 1;
}

const doc = window.document;

// 1. Канвас создан и навешен в body.
const canvas = doc.getElementById("snow-overlay");
check("canvas#snow-overlay создан", !!canvas);
check("canvas в body", canvas && canvas.parentNode === doc.body);
check("класс snow-overlay", canvas && canvas.classList.contains("snow-overlay"));
check("aria-hidden=true", canvas && canvas.getAttribute("aria-hidden") === "true");

// 2. Канвас активен (снег включён по умолчанию).
check("snow-overlay.is-active", canvas && canvas.classList.contains("is-active"));

// 3. Кнопка найдена и синхронизирована.
const button = doc.getElementById("snow-toggle");
check("кнопка #snow-toggle найдена", !!button);
check("aria-pressed=true", button && button.getAttribute("aria-pressed") === "true");
check("is-on", button && button.classList.contains("is-on"));
check(
    "подпись «Снежок: Вкл»",
    button && button.querySelector(".snow-toggle-label").textContent === "Снежок: Вкл"
);
check("title=Выключить снег", button && button.getAttribute("title") === "Выключить снег");

// 4. Анимация запущена и что-то рисуется.
check("requestAnimationFrame вызван", typeof window.__raf === "function");
if (typeof window.__raf === "function") {
    window.__raf(16.67);
    check("clearRect выполнен", window.__ctx && window.__ctx.cleared > 0);
    check("снежинки нарисованы (arc)", window.__ctx && window.__ctx.arcs > 0,
        window.__ctx ? "arcs=" + window.__ctx.arcs : "нет контекста");
    check("размер канваса по devicePixelRatio",
        canvas.width > 0 && canvas.height > 0,
        canvas.width + "x" + canvas.height);
}

// 5. Переключение кнопкой: выкл.
button.dispatchEvent(new window.Event("click", { bubbles: true }));
check("после клика aria-pressed=false", button.getAttribute("aria-pressed") === "false");
check("подпись «Снежок: Выкл»",
    button.querySelector(".snow-toggle-label").textContent === "Снежок: Выкл");
check("канвас не active", !canvas.classList.contains("is-active"));
check("сохранено в localStorage", window.localStorage.getItem("forum.snow.enabled") === "0");

// 6. Переключение обратно: вкл.
button.dispatchEvent(new window.Event("click", { bubbles: true }));
check("после 2-го клика aria-pressed=true", button.getAttribute("aria-pressed") === "true");
check("канвас снова active", canvas.classList.contains("is-active"));
check("localStorage=1", window.localStorage.getItem("forum.snow.enabled") === "1");

// 7. Прозрачность: снег не перехватывает клики.
const css = fs.readFileSync(path.join(SRC, "snow.css"), "utf8");
check("snow.css: pointer-events: none", /snow-overlay[\s\S]*?pointer-events:\s*none/.test(css));
check("snow.css: position: fixed", /snow-overlay[\s\S]*?position:\s*fixed/.test(css));
check("snow.css: z-index 2000", /z-index:\s*2000/.test(css));

// 8. Ошибок в консоли нет.
check("без ошибок в консоли", errors.length === 0, errors.join(" | "));

console.log(process.exitCode ? "\n=== ЕСТЬ ОШИБКИ ===" : "\n=== ВСЁ ПРОШЛО ===");
