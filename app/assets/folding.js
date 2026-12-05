// Свёртывание разделов статьи по заголовку. Состояние лежит в localStorage отдельно для каждого
// адреса. Файл стоит в <head> без defer: читатель видит статью сразу свёрнутой.
(function () {
  var STORAGE_KEY = "samizdat:folds";
  var HEADING_SELECTOR = "h2, h3, h4, h5, h6";
  // Граница раздела — любой заголовок, первого уровня в том числе.
  var ANY_HEADING = /^H[1-6]$/;

  document.addEventListener("click", function (event) {
    var heading = foldable(event.target);
    if (!heading) return;
    // Щелчок по ссылке, знаку врезки или полю внутри заголовка не сворачивает раздел.
    if (event.target.closest("a[href], button, input, select, textarea, label, summary")) return;
    // Читатель выделяет текст заголовка: событие click приходит и в конце выделения.
    var selection = window.getSelection();
    if (selection && selection.toString()
        && (heading.contains(selection.anchorNode) || heading.contains(selection.focusNode))) {
      return;
    }
    toggle(heading);
  });

  document.addEventListener("keydown", function (event) {
    if (event.key !== "Enter" && event.key !== " ") return;
    var heading = foldable(event.target);
    // Ссылка внутри заголовка сама отвечает на Enter и пробел.
    if (!heading || event.target !== heading) return;
    // Пробел иначе прокручивает статью.
    if (event.key === " ") event.preventDefault();
    toggle(heading);
  });

  // Браузер прокрутил к цели, когда она была свёрнута или закрыта. Разворачиваем и едем заново.
  function followHash() {
    if (!applyFolding() || !location.hash) return;
    var target = hashTarget();
    if (target) target.scrollIntoView();
  }

  document.addEventListener("hashchange", followHash);
  document.addEventListener("DOMContentLoaded", followHash);

  function foldable(target) {
    var heading = target.closest("main article " + HEADING_SELECTOR);
    if (heading && heading.id) return heading;
    return null;
  }

  function isFoldable(element) {
    return element.matches("main article " + HEADING_SELECTOR + "[id]");
  }

  // Возвращает true, если развёрнут хоть один раздел или врезка.
  function applyFolding() {
    var article = document.querySelector("main article");
    if (!article) return false;
    unmark(article);
    article.querySelectorAll(HEADING_SELECTOR + "[id]").forEach(function (heading) {
      heading.setAttribute("tabindex", "0");
    });
    var state = readState();
    var ids = state[location.pathname] || [];
    var found = [];
    ids.forEach(function (id) {
      var heading = document.getElementById(id);
      if (!heading || !isFoldable(heading)) return;
      collapse(heading);
      found.push(id);
    });
    if (ids.length && !found.length) {
      // Статья изменилась: сохранённые заголовки больше не существуют.
      delete state[location.pathname];
      try {
        localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
      } catch (e) {
        // Отказ не мешает статье: сохранённый список останется до следующей загрузки.
      }
    }
    return openAbove(location.hash ? hashTarget() : null);
  }

  function toggle(heading) {
    if (heading.classList.contains("is-collapsed")) expand(heading);
    else collapse(heading);
    var state = readState();
    var ids = state[location.pathname] || [];
    var at = ids.indexOf(heading.id);
    if (heading.classList.contains("is-collapsed")) {
      if (at === -1) ids.push(heading.id);
    } else if (at !== -1) {
      ids.splice(at, 1);
    }
    state[location.pathname] = ids;
    writeState(state);
  }

  function collapse(heading) {
    heading.classList.add("is-collapsed");
    heading.setAttribute("aria-expanded", "false");
    forEachSectionElement(heading, function (element) { element.classList.add("is-folded"); });
  }

  function expand(heading) {
    heading.classList.remove("is-collapsed");
    heading.removeAttribute("aria-expanded");
    forEachSectionElement(heading, function (element) { element.classList.remove("is-folded"); });
  }

  function forEachSectionElement(heading, action) {
    for (var element = heading.nextElementSibling; element; element = element.nextElementSibling) {
      if (ANY_HEADING.test(element.tagName)) break;
      action(element);
    }
  }

  function unmark(article) {
    article.querySelectorAll(HEADING_SELECTOR).forEach(function (heading) {
      heading.classList.remove("is-collapsed");
      heading.removeAttribute("aria-expanded");
      heading.removeAttribute("tabindex");
    });
    article.querySelectorAll(".is-folded").forEach(function (element) {
      element.classList.remove("is-folded");
    });
  }

  // Возвращает true, если открыта хоть одна врезка над целью.
  // Класс is-collapsed врезки ставит сервер, его не трогаем.
  function openAbove(target) {
    var opened = false;
    var start = target && target.closest("details");
    for (var box = start; box; box = box.parentElement.closest("details")) {
      if (!box.open) {
        box.open = true;
        opened = true;
      }
    }
    return opened;
  }

  function hashTarget() {
    var id = location.hash.slice(1);
    try {
      id = decodeURIComponent(id);
    } catch (e) {
      // Битая кодировка в адресе: ищем id как есть.
    }
    return document.getElementById(id);
  }

  function readState() {
    try {
      var state = JSON.parse(localStorage.getItem(STORAGE_KEY));
      // Массив или мусор вместо объекта статей не даёт сохранить состояние.
      if (state && typeof state === "object" && !Array.isArray(state)) return state;
    } catch (e) {
      // Приватный режим и т.п. — разделы развёрнуты.
    }
    return {};
  }

  function writeState(state) {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
    } catch (e) {
      // Не запомнили — раздел свёрнут только до перезагрузки.
    }
  }

  window.applyFolding = applyFolding;
})();
