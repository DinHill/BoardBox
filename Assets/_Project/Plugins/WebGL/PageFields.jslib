// Real text boxes of the page, laid over the game's own on phones and tablets. A tap lands on the real one, which is the
// only way that opens the keyboard on every phone. The game places them, and reads what happened once a frame.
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
        if (event.key !== "Enter" || event.isComposing) return;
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
      window.scrollTo(0, 0);
      Module["canvas"].focus({ preventScroll: true });
    }
  },

  BoardBoxFieldsNeeded: function () {
    return navigator.maxTouchPoints > 0 && !!(window.matchMedia && window.matchMedia("(pointer: coarse)").matches);
  },
  BoardBoxFieldsStart: function () {
    // A tap next to the box closes the keyboard, after the game has had the tap.
    Module["canvas"].addEventListener("touchend", function () {
      setTimeout(function () {
        for (var id in BoardBoxFields.boxes) {
          if (BoardBoxFields.boxes[id] === document.activeElement) return document.activeElement.blur();
        }
      }, 0);
    });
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
