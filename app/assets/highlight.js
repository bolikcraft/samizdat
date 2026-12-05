// Код в статье подсвечивается в браузере: сервер отдаёт только класс языка.
// Библиотека грузится, только когда на странице есть блок с языком.
(function () {
  var BLOCKS = "main pre > code[class*=\"language-\"]";
  var loading = null;

  function run() {
    var blocks = Array.from(document.querySelectorAll(BLOCKS));
    if (blocks.length === 0) return Promise.resolve();
    return load().then(function (hljs) {
      blocks.forEach(function (code) { highlight(hljs, code); });
    }).catch(function () {
      // Библиотека не загрузилась: блоки остаются без подсветки.
    });
  }

  function highlight(hljs, code) {
    var match = /(?:^|\s)language-(\S+)/.exec(code.className);
    if (!match || !hljs.getLanguage(match[1])) return;
    hljs.highlightElement(code);
  }

  function load() {
    if (!loading) {
      loading = new Promise(function (resolve, reject) {
        var script = document.createElement("script");
        script.src = "/_app/vendor/highlight.min.js";
        script.addEventListener("load", function () { resolve(window.hljs); });
        script.addEventListener("error", reject);
        document.head.appendChild(script);
      });
    }
    return loading;
  }

  run();
  // Переход без перезагрузки меняет только детей <main>: navigation.js зовёт поиск после замены.
  window.highlightCode = run;
})();
