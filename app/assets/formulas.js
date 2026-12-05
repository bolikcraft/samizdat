// Формулы в статье рисует KaTeX в браузере: сервер отдаёт только текст в ограждениях \( и \[.
// Библиотека грузится, только когда на странице есть формула.
(function () {
  var FORMULAS = "main .math:not([data-formula])";
  var loading = null;

  function run() {
    var items = Array.from(document.querySelectorAll(FORMULAS));
    if (items.length === 0) return Promise.resolve();
    return load().then(function (katex) {
      items.forEach(function (item) { draw(katex, item); });
    }).catch(function () {
      // Библиотека не загрузилась: элементы остаются с исходным текстом.
    });
  }

  function draw(katex, item) {
    var source = item.textContent;
    var tex = source.trim().replace(/^\\[\[(](.*)\\[\])]$/s, "$1");
    try {
      katex.render(tex, item, {
        displayMode: item.tagName === "DIV",
        throwOnError: false,
        strict: "ignore"
      });
      item.setAttribute("data-formula", "done");
    } catch (error) {
      item.setAttribute("data-formula", "error");
      item.textContent = source;
    }
  }

  function load() {
    if (!loading) {
      var style = document.createElement("link");
      style.rel = "stylesheet";
      style.href = "/_app/vendor/katex/katex.min.css";
      document.head.appendChild(style);
      loading = new Promise(function (resolve, reject) {
        var script = document.createElement("script");
        script.src = "/_app/vendor/katex/katex.min.js";
        script.addEventListener("load", function () { resolve(window.katex); });
        script.addEventListener("error", reject);
        document.head.appendChild(script);
      });
    }
    return loading;
  }

  run();
  // navigation.js после мягкого перехода заменяет содержимое <main>,
  // поэтому формулы нужно рисовать заново.
  window.drawFormulas = run;
})();
