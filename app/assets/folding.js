// Свёртывание разделов статьи по заголовку. Состояние лежит в localStorage отдельно для каждого
// адреса. Файл стоит в <head> без defer: читатель видит статью сразу свёрнутой.
(function () {
  var STORAGE_KEY = "samizdat:folds";
  var HEADING_SELECTOR = "h2, h3, h4, h5, h6";
  // Граница раздела — сосед-заголовок того же или более высокого уровня.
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

  // Событие доходит только до window: document его не получает.
  window.addEventListener("hashchange", followHash);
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
      writeState(state);
    }
    return openAbove(location.hash ? hashTarget() : null, state);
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
    setCollapsed(heading, true);
  }

  function expand(heading) {
    setCollapsed(heading, false);
  }

  function setCollapsed(heading, collapsed) {
    heading.classList.toggle("is-collapsed", collapsed);
    if (collapsed) heading.setAttribute("aria-expanded", "false");
    else heading.removeAttribute("aria-expanded");
    forEachSectionElement(heading, function (element) {
      element.classList.toggle("is-folded", collapsed);
    });
  }

  function forEachSectionElement(heading, action) {
    // Вложенные заголовки раздела heading, свёрнутые сами: их тело остаётся в своём состоянии.
    var inner = [];
    for (var element = heading.nextElementSibling; element; element = element.nextElementSibling) {
      if (ANY_HEADING.test(element.tagName)) {
        while (inner.length && level(element) <= level(inner[inner.length - 1])) inner.pop();
        if (level(element) <= level(heading)) break;
        var own = inner.length === 0;
        if (isFoldable(element) && element.classList.contains("is-collapsed")) inner.push(element);
        if (own) action(element);
        continue;
      }
      if (!inner.length) action(element);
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

  // Разворачивает разделы и врезки над целью. Возвращает true, если хоть одна была закрыта.
  // Класс is-collapsed врезки ставит сервер, его не трогаем.
  function openAbove(target, state) {
    var opened = false;
    var start = target && target.closest("details");
    for (var box = start; box; box = box.parentElement.closest("details")) {
      if (!box.open) {
        box.open = true;
        opened = true;
      }
    }
    var ids = state[location.pathname] || [];
    var unfolded = false;
    // Цель — сам свёрнутый заголовок или элемент раздела. Развернув заголовок, идём дальше:
    // он может лежать в другом свёрнутом разделе.
    for (var folded = target; folded;) {
      if (folded.classList.contains("is-collapsed")) {
        expand(folded);
        var at = ids.indexOf(folded.id);
        if (at !== -1) ids.splice(at, 1);
        unfolded = true;
      } else if (folded = folded.closest(".is-folded")) {
        var heading = ownerHeading(folded);
        if (!heading) {
          folded.classList.remove("is-folded");
          continue;
        }
        expand(heading);
        var owner = ids.indexOf(heading.id);
        if (owner !== -1) ids.splice(owner, 1);
        unfolded = true;
        folded = heading;
      }
      if (folded) folded = folded.closest(".is-folded");
    }
    if (unfolded) {
      state[location.pathname] = ids;
      writeState(state);
    }
    return opened || unfolded;
  }

  // Заголовок свёрнутого раздела, которому принадлежит element, или null.
  function ownerHeading(element) {
    var candidate = null;
    for (var prev = element.previousElementSibling; prev; prev = prev.previousElementSibling) {
      if (!ANY_HEADING.test(prev.tagName)) continue;
      // Раздел кандидата кончается заголовком его уровня и выше.
      if (candidate && level(prev) <= level(candidate)) break;
      if (!candidate && isFoldable(prev) && prev.classList.contains("is-collapsed")) {
        candidate = prev;
      }
    }
    return candidate;
  }

  function level(element) {
    return Number(element.tagName.slice(1));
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
