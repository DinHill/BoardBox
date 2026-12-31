// Real text boxes of the page, laid over the game's own. A tap or click lands on the real one: the only way that opens the
// keyboard on every phone, and that lets every keyboard language work on computers (Vietnamese Telex, for example).
// The game places them, and reads what happened once a frame.
var PageFields = {
  $BoardBoxFields: {
    boxes: {},
    events: [],
    // The same numbers as PageFieldKind.
    CODE: 2,
    MESSAGE: 3,

    tell: function (id, what, text) {
      BoardBoxFields.events.push(id + "\n" + what + "\n" + (text || ""));
    },

    make: function (id, kind, hint, longest) {
      var box = document.createElement("input");
      box.type = "text";
      box.placeholder = hint;
      box.setAttribute("aria-label", hint || (kind === BoardBoxFields.CODE ? "Room code" : "Text"));
      box.autocomplete = "off";
      box.spellcheck = false;
      box.setAttribute("autocorrect", kind === BoardBoxFields.MESSAGE ? "on" : "off");
      box.setAttribute("autocapitalize", ["words", "off", "characters", "sentences"][kind]);
      box.setAttribute("inputmode", kind === 1 ? "numeric" : "text");
      box.setAttribute("enterkeyhint", kind === BoardBoxFields.MESSAGE ? "send" : "done");
      if (longest > 0) box.maxLength = longest;
      box.style.cssText = "position:absolute;box-sizing:border-box;margin:0;padding:0 .7em;border:2px solid #D88B14;border-radius:.7em;outline:none;" +
        "background:#FFFFFF;color:#2B1A33;font-family:inherit;opacity:0;-webkit-appearance:none;appearance:none;touch-action:manipulation";

      // While somebody is typing a word with accents, the text belongs to their keyboard.
      box.composing = false;
      box.addEventListener("compositionstart", function () { box.composing = true; });
      box.addEventListener("compositionend", function () {
        box.composing = false;
        BoardBoxFields.settle(box);
      });
      box.addEventListener("input", function () {
        box.wanted = null;
        BoardBoxFields.tell(id, "text", box.value);
      });
      box.addEventListener("keydown", function (event) {
        if (event.isComposing) return;
        if (event.key === "Tab" || event.key === "Escape") {
          // What comes next is the game's: a button that only it knows, or closing its window.
          event.preventDefault();
          BoardBoxFields.tell(id, event.key === "Escape" ? "escape" : event.shiftKey ? "previous" : "next");
          return box.blur();
        }
        if (event.key !== "Enter") return;
        event.preventDefault();
        BoardBoxFields.tell(id, "enter");
        if (kind !== BoardBoxFields.MESSAGE) box.blur();
      });
      box.addEventListener("focus", function () {
        // The room code keeps the game's six boxes. Everywhere else the real box shows itself, with its cursor.
        if (kind !== BoardBoxFields.CODE) box.style.opacity = 1;
        BoardBoxFields.tell(id, "focus");
      });
      box.addEventListener("blur", function () {
        box.style.opacity = 0;
        box.composing = false;
        BoardBoxFields.settle(box);
        BoardBoxFields.tell(id, "blur");
        setTimeout(BoardBoxFields.closed, 0);
      });
      return box;
    },

    settle: function (box) {
      if (box.wanted == null) return;
      box.value = box.wanted;
      box.wanted = null;
    },

    // The keyboard is gone: phones may leave the page pushed up, and the game takes the keys again.
    closed: function () {
      if (document.activeElement && document.activeElement !== document.body) return;
      if (!document.documentElement.classList.contains("toolbar-scroll")) window.scrollTo(0, 0);
      Module["canvas"].focus({ preventScroll: true });
    }
  },

  BoardBoxFieldsStart: function () {
    // A tap or click next to the box ends the typing, after the game has had it.
    var leave = function () {
      setTimeout(function () {
        for (var id in BoardBoxFields.boxes) {
          if (BoardBoxFields.boxes[id] === document.activeElement) return document.activeElement.blur();
        }
        BoardBoxFields.closed();
      }, 0);
    };
    Module["canvas"].addEventListener("touchend", leave);
    Module["canvas"].addEventListener("mousedown", leave);
  },
  // Left, top, width, height and the letters are shares of the game's own size.
  BoardBoxFieldsShow: function (id, kind, left, top, width, height, letters, longest, hint) {
    var canvas = Module["canvas"], box = BoardBoxFields.boxes[id];
    if (!box) {
      box = BoardBoxFields.boxes[id] = BoardBoxFields.make(id, kind, UTF8ToString(hint), longest);
      canvas.parentNode.appendChild(box);
    }
    box.style.left = left * 100 + "%";
    box.style.top = top * 100 + "%";
    box.style.width = width * 100 + "%";
    box.style.height = height * 100 + "%";
    // Under 16 pixels, iPhones zoom in on the box.
    box.style.fontSize = Math.max(16, letters * canvas.clientHeight) + "px";
  },
  BoardBoxFieldsWrite: function (id, text) {
    var box = BoardBoxFields.boxes[id];
    if (!box) return;
    box.wanted = UTF8ToString(text);
    if (!box.composing || !box.wanted) BoardBoxFields.settle(box);
  },
  BoardBoxFieldsFocus: function (id) {
    var box = BoardBoxFields.boxes[id];
    if (!box || box === document.activeElement || (window.matchMedia && window.matchMedia("(pointer: coarse)").matches)) return;
    box.focus({ preventScroll: true });
    box.setSelectionRange(box.value.length, box.value.length);
  },
  BoardBoxFieldsHide: function (id) {
    var box = BoardBoxFields.boxes[id];
    if (!box) return;
    delete BoardBoxFields.boxes[id];
    box.remove();
    setTimeout(BoardBoxFields.closed, 0);
  },
  BoardBoxFieldsRead: function () {
    return BoardBoxFields.events.length ? stringToNewUTF8(BoardBoxFields.events.shift()) : 0;
  }
};

autoAddDeps(PageFields, "$BoardBoxFields");
mergeInto(LibraryManager.library, PageFields);
