// Формы статьи — видимость и «Поделиться» — отправляются скриптом, и страница остаётся на месте:
// ответом приходит она же целиком, из ответа берутся свежие блоки и встают вместо старых.
// Сервер про это не знает и всегда отвечает редиректом на статью: без скрипта форма уходит
// обычным POST, и браузер рисует страницу заново.
// Форма с data-confirm сначала показывает своё окно вопроса.
(function () {
  var SWAPPED = "form.visibility-form, form.share-form";

  // Что забирается из ответа. «Поделиться» целиком: там меняется и ссылка, и набор форм.
  // Только прямые дети <main>: в тексте статьи бывают элементы с теми же классами.
  var BLOCKS = [".visibility-form", "details.share"];

  var main = document.querySelector("main");
  var canSwap = !!(main && window.fetch && window.DOMParser && window.FormData);

  document.addEventListener("submit", function (event) {
    var form = event.target;
    // Форма с data-confirm сначала показывает окно вопроса. Отказ — форма не уходит.
    var question = form.getAttribute("data-confirm");
    if (question) {
      event.preventDefault();
      ask(form, question);
      return;
    }
    var button = submitter(form, event.submitter);
    if (button) button.classList.add("is-busy");

    // Прочие формы уходят как есть: страница перезагрузится, и отметка уйдёт вместе с ней.
    if (!canSwap || !form.matches(SWAPPED)) return;

    event.preventDefault();

    fetch(form.action, {
      method: "POST",
      body: new FormData(form),
      credentials: "same-origin",
      headers: { "X-Requested-With": "fetch" },
    }).then(function (response) {
      if (!response.ok) throw new Error("HTTP " + response.status);
      return response.text();
    }).then(function (html) {
      swap(html, button);
    }).catch(function () {
      // Отказ сервера или обрыв связи: отправляем форму по-настоящему, пусть браузер покажет
      // ответ как есть. Кнопки этих форм без name, отправка без них ничего не теряет.
      if (button) button.classList.remove("is-busy");
      form.submit();
    });
  });

  // Возврат «назад» отдаёт страницу из памяти браузера вместе с отметкой — снимаем её.
  window.addEventListener("pageshow", function () {
    document.querySelectorAll("button.is-busy").forEach(function (button) {
      button.classList.remove("is-busy");
    });
  });

  // Кнопку знает само событие, но форму отправляют и вводом в поле — тогда берём первую.
  function submitter(form, pressed) {
    if (pressed && pressed.form === form) return pressed;
    return form.querySelector("button[type=submit], button:not([type])");
  }

  // Окно вопроса: одно на страницу, вне <main>, который меняет мягкий переход. Системное окно
  // браузера тема не красит, поэтому разметку строим сами, а вид задаёт тема.
  var dialog = null;
  var pending = null;

  function ask(form, question) {
    if (!dialog) dialog = build();
    pending = form;
    dialog.querySelector(".confirm-question").textContent = question;
    // Подтверждение называется как кнопка отправки самой формы.
    var button = submitter(form);
    dialog.querySelector(".confirm-ok").textContent = button ? button.textContent : "";
    dialog.querySelector(".confirm-cancel").textContent =
      form.getAttribute("data-confirm-cancel") || "";
    dialog.showModal();
    // Фокус на отказе: Enter сразу после открытия ничего не отправляет.
    dialog.querySelector(".confirm-cancel").focus();
  }

  function build() {
    var element = document.createElement("dialog");
    element.className = "confirm";
    element.setAttribute("aria-labelledby", "samizdat-confirm-question");
    element.innerHTML = '<p class="confirm-question" id="samizdat-confirm-question"></p>' +
      '<div class="confirm-actions">' +
      '<button type="button" class="confirm-cancel"></button>' +
      '<button type="button" class="confirm-ok"></button></div>';
    document.body.appendChild(element);

    element.addEventListener("click", function (event) {
      if (event.target.closest(".confirm-cancel")) element.close();
      else if (event.target.closest(".confirm-ok")) {
        var form = pending;
        element.close();
        // submit() не вызывает событие submit: второго вопроса не будет.
        if (form) form.submit();
      } else if (event.target === element) {
        // Цель щелчка — само окно и по затемнению, и по его полю. Различаем по координатам.
        var box = element.getBoundingClientRect();
        if (event.clientX < box.left || event.clientX > box.right ||
            event.clientY < box.top || event.clientY > box.bottom) element.close();
      }
    });
    return element;
  }

  function swap(html, button) {
    var fresh = new DOMParser().parseFromString(html, "text/html");

    BLOCKS.forEach(function (selector) {
      var live = main.querySelector(":scope > " + selector);
      var next = fresh.querySelector("main > " + selector);
      if (!live || !next) return;

      // Раскрытие «Поделиться» держит читатель, а в ответе блок всегда закрыт.
      if (live.open) next.open = true;

      var hadFocus = !!button && live.contains(button) && document.activeElement === button;
      live.replaceWith(next);
      // Нажатая кнопка ушла вместе с блоком, и фокус упал на страницу — возвращаем его на замену.
      if (hadFocus) {
        var again = next.querySelector("button");
        if (again) again.focus();
      }
    });

    markNav(fresh);
  }

  // Ссылка статьи в дереве бледнеет, пока статья закрыта. Дерево лежит вне обновляемых блоков,
  // поэтому метку переносим руками.
  function markNav(fresh) {
    var live = document.querySelector("#nav-tree a[aria-current=page]");
    var next = fresh.querySelector("#nav-tree a[aria-current=page]");
    if (live && next) live.className = next.className;
  }

  // «Назад» при открытом окне меняет страницу под ним. Окно закрываем: иначе подтверждение
  // ушло бы от формы прежней статьи.
  if (typeof window.Navigation === "function" && window.navigation instanceof window.Navigation) {
    navigation.addEventListener("navigate", function () {
      if (dialog && dialog.open) dialog.close();
    });
  }

  // Раскрытая панель «Поделиться» закрывается щелчком мимо неё. Слушаем document: блок
  // заменяется новым после отправки формы, и слушатель на самом блоке пропадёт вместе с ним.
  document.addEventListener("click", function (event) {
    var share = main && main.querySelector(":scope > details.share[open]");
    if (share && !share.contains(event.target)) share.open = false;
  });
})();
