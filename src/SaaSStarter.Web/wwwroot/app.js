// Dropdown menus (<details class="dropdown">): close on outside click or Escape.
document.addEventListener("click", (e) => {
  document.querySelectorAll("details.dropdown[open]").forEach((d) => {
    if (!d.contains(e.target)) d.removeAttribute("open");
  });
});
document.addEventListener("keydown", (e) => {
  if (e.key !== "Escape") return;
  document.querySelectorAll("details.dropdown[open]").forEach((d) => {
    d.removeAttribute("open");
    d.querySelector("summary")?.focus();
  });
});

// Theme: light, dark or system. Saved in a cookie so the server renders the right theme next time.
function setTheme(pref) {
  document.cookie = "theme=" + pref + "; path=/; max-age=31536000; samesite=lax";
  document.documentElement.setAttribute("data-theme-pref", pref);
  window.__applyTheme();
  markThemeChoices();
}
function markThemeChoices() {
  const pref = document.documentElement.getAttribute("data-theme-pref") || "system";
  document.querySelectorAll("[data-set-theme]").forEach((b) => {
    const active = b.dataset.setTheme === pref;
    b.classList.toggle("is-active", active);
    b.setAttribute("aria-pressed", active ? "true" : "false");
  });
}
document.addEventListener("click", (e) => {
  const choice = e.target.closest("[data-set-theme]");
  if (choice) {
    e.preventDefault();
    setTheme(choice.dataset.setTheme);
    return;
  }
  const toggle = e.target.closest("[data-toggle-theme]");
  if (toggle) {
    e.preventDefault();
    setTheme(document.documentElement.getAttribute("data-bs-theme") === "dark" ? "light" : "dark");
  }
});
window.matchMedia("(prefers-color-scheme: dark)").addEventListener("change", () => window.__applyTheme());
if (window.Blazor) {
  // After Blazor's enhanced navigation swaps the page, re-apply the theme choice.
  Blazor.addEventListener("enhancedload", () => { window.__applyTheme(); markThemeChoices(); });
}
markThemeChoices();

// ---------------------------------------------------------------------------------------------
// Pop-up notifications. Server-rendered messages marked data-toast become toasts in the corner.
// Call window.toast("success" | "error" | "warning" | "info", "Message") from your own scripts too.
// ---------------------------------------------------------------------------------------------
const TOAST_ICONS = {
  success: "<circle cx='12' cy='12' r='10'/><path d='m9 12 2 2 4-4'/>",
  error: "<circle cx='12' cy='12' r='10'/><path d='m15 9-6 6'/><path d='m9 9 6 6'/>",
  warning: "<path d='m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3'/><path d='M12 9v4'/><path d='M12 17h.01'/>",
  info: "<circle cx='12' cy='12' r='10'/><path d='M12 16v-4'/><path d='M12 8h.01'/>",
};
const svg = (paths, size) =>
  `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths}</svg>`;

function toast(kind, content) {
  const region = document.getElementById("toasts");
  if (!region) return;
  kind = TOAST_ICONS[kind] ? kind : "info";
  const closeLabel = document.getElementById("toast-labels")?.dataset.close || "Close";
  const el = document.createElement("div");
  el.className = `toast-card toast-${kind}`;
  el.setAttribute("role", kind === "error" || kind === "warning" ? "alert" : "status");
  el.innerHTML =
    `<span class="toast-icon">${svg(TOAST_ICONS[kind], 20)}</span>` +
    `<div class="toast-body"></div>` +
    `<button type="button" class="toast-close" aria-label="${closeLabel}">${svg("<path d='M18 6 6 18'/><path d='m6 6 12 12'/>", 16)}</button>` +
    `<span class="toast-timer"></span>`;
  const body = el.querySelector(".toast-body");
  if (content instanceof Node) body.append(...content.childNodes); else body.textContent = content;
  region.append(el);
  requestAnimationFrame(() => el.classList.add("is-shown"));

  // Successes fade away on their own; problems stay until the reader closes them.
  const lasts = kind === "success" || kind === "info" ? 4500 : 0;
  let timer, remaining = lasts, started;
  const close = () => {
    clearTimeout(timer);
    el.classList.remove("is-shown");
    el.addEventListener("transitionend", () => el.remove(), { once: true });
    setTimeout(() => el.remove(), 400);
  };
  const run = () => {
    if (!lasts) return;
    started = Date.now();
    el.style.setProperty("--toast-duration", remaining + "ms");
    el.classList.add("is-timing");
    timer = setTimeout(close, remaining);
  };
  const pause = () => {
    if (!lasts) return;
    clearTimeout(timer);
    remaining -= Date.now() - started;
    el.classList.remove("is-timing");
  };
  el.addEventListener("mouseenter", pause);
  el.addEventListener("mouseleave", run);
  el.addEventListener("focusin", pause);
  el.querySelector(".toast-close").addEventListener("click", close);
  if (!lasts) el.classList.add("is-sticky");
  run();
}
window.toast = toast;

function showPageToasts() {
  document.querySelectorAll("[data-toast]:not([data-toast-shown])").forEach((source) => {
    source.setAttribute("data-toast-shown", "");
    const kind = source.dataset.toast ||
      (source.classList.contains("alert-success") ? "success"
        : source.classList.contains("alert-danger") ? "error"
        : source.classList.contains("alert-warning") ? "warning" : "info");
    toast(kind, source.cloneNode(true));
  });
}

// ---------------------------------------------------------------------------------------------
// Confirmation dialog for forms or buttons marked data-confirm (deleting, removing, leaving...).
// ---------------------------------------------------------------------------------------------
document.addEventListener("submit", (e) => {
  const form = e.target;
  const submitter = e.submitter;
  const source = submitter?.closest("[data-confirm]") || form.closest("[data-confirm]");
  if (!source || form.dataset.confirmed === "1") {
    delete form.dataset.confirmed;
    return;
  }
  const dialog = document.getElementById("confirm-dialog");
  if (!dialog?.showModal) return; // very old browser: just submit
  e.preventDefault();
  e.stopImmediatePropagation();

  const ok = dialog.querySelector(".confirm-ok");
  const cancel = dialog.querySelector("button[value=cancel]");
  const danger = (source.dataset.confirmKind || "") === "danger";
  dialog.querySelector("#confirm-title").textContent = source.dataset.confirm;
  const text = dialog.querySelector("#confirm-text");
  text.textContent = source.dataset.confirmText || "";
  text.hidden = !source.dataset.confirmText;
  ok.textContent = source.dataset.confirmOk || ok.dataset.defaultLabel;
  cancel.textContent = source.dataset.confirmCancel || cancel.dataset.defaultLabel;
  ok.className = "btn confirm-ok " + (danger ? "btn-danger" : "btn-primary");
  dialog.classList.toggle("is-danger", danger);

  dialog.returnValue = "";
  dialog.addEventListener("close", () => {
    if (dialog.returnValue !== "ok") {
      submitter?.focus();
      return;
    }
    form.dataset.confirmed = "1";
    if (submitter) submitter.disabled = false;
    form.requestSubmit(submitter && form.contains(submitter) ? submitter : undefined);
  }, { once: true });
  dialog.showModal();
  (danger ? cancel : ok).focus(); // for destructive actions, the safe choice has focus
}, true);

// Clicking the dimmed backdrop cancels.
document.addEventListener("click", (e) => {
  if (e.target.id === "confirm-dialog") e.target.close("cancel");
});

showPageToasts();
if (window.Blazor) {
  Blazor.addEventListener("enhancedload", showPageToasts);
}

// ---------------------------------------------------------------------------------------------
// Collapsible sidebar (desktop). The choice is kept in a cookie so the server renders it the same way next time.
// ---------------------------------------------------------------------------------------------
function markSidebar() {
  const collapsed = document.documentElement.getAttribute("data-sidebar") === "collapsed";
  document.querySelectorAll("[data-toggle-sidebar]").forEach((b) => b.setAttribute("aria-expanded", collapsed ? "false" : "true"));
  document.querySelectorAll(".app-sidebar .side-link, .app-sidebar .org-switch-button, .app-sidebar .user-button").forEach((link) => {
    const label = link.querySelector(".side-label, .org-switch-name, .user-email");
    if (label) link.setAttribute("data-tip", label.textContent.trim());
  });
}
function toggleSidebar() {
  const root = document.documentElement;
  const collapsed = root.getAttribute("data-sidebar") !== "collapsed";
  root.setAttribute("data-sidebar", collapsed ? "collapsed" : "expanded");
  document.cookie = "sidebar=" + (collapsed ? "collapsed" : "expanded") + "; path=/; max-age=31536000; samesite=lax";
  document.querySelectorAll("details.dropdown[open]").forEach((d) => d.removeAttribute("open"));
  markSidebar();
}
document.addEventListener("click", (e) => {
  if (e.target.closest("[data-toggle-sidebar]")) {
    e.preventDefault();
    toggleSidebar();
  }
});
document.addEventListener("keydown", (e) => {
  // Ctrl+B / Cmd+B, unless the person is typing.
  if (e.key.toLowerCase() !== "b" || !(e.ctrlKey || e.metaKey) || e.altKey || e.shiftKey) return;
  if (e.target.closest("input, textarea, select, [contenteditable=true]")) return;
  if (!document.querySelector(".app-sidebar")) return;
  e.preventDefault();
  toggleSidebar();
});
markSidebar();
if (window.Blazor) {
  Blazor.addEventListener("enhancedload", markSidebar);
}
