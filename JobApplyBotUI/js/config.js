(function () {
  "use strict";

  /* ── Theme engine ─────────────────────────────────────────────
     Runs before api.js on every page. Reads the stored preference,
     applies it to <html data-theme="..."> immediately, and exposes
     a tiny API used by the toggle buttons on every page.          */
  var THEME_KEY = "jobapplybot.theme";

  function storedTheme() {
    try { return window.localStorage.getItem(THEME_KEY) || "light"; }
    catch (error) { return "light"; }
  }

  function isDark() {
    return document.documentElement.dataset.theme === "dark";
  }

  function apply(theme) {
    document.documentElement.dataset.theme = theme;
    try { window.localStorage.setItem(THEME_KEY, theme); }
    catch (error) { console.warn("Theme preference could not be stored.", error); }
    var glyph = theme === "dark" ? "\u2600" : "\u263D";
    var label = theme === "dark" ? "Switch to light mode" : "Switch to dark mode";
    document.querySelectorAll("[data-theme-toggle]").forEach(function (button) {
      var icon = button.querySelector("[data-theme-glyph]");
      if (icon) {
        icon.textContent = glyph;
        var textSpan = button.querySelectorAll("span:not([data-theme-glyph])");
        if (textSpan.length) textSpan[textSpan.length - 1].textContent = theme === "dark" ? "Light mode" : "Dark mode";
      } else {
        button.textContent = glyph;
      }
      button.setAttribute("aria-label", label);
      button.title = label;
    });
  }

  function toggle() {
    apply(isDark() ? "light" : "dark");
  }

  // Apply saved theme immediately (before first paint of the page body)
  apply(storedTheme());

  window.JobApplyTheme = { toggle: toggle, isDark: isDark, apply: apply };

  /* ── Existing API base URL configuration ────────────────────── */
  var storedUrl = "";
  try {
    storedUrl = window.localStorage.getItem("jobapplybot.apiBaseUrl") || "";
  } catch (error) {
    console.warn("Browser storage is unavailable; configure the API URL for this session.", error);
  }
  window.JobApplyConfig = {
    apiBaseUrl: (storedUrl || "http://jobbot.runasp.net").replace(/\/+$/, ""),
    apiBaseUrlStorageKey: "jobapplybot.apiBaseUrl",
    tokenStorageKey: "jobapplybot.authToken",
    userStorageKey: "jobapplybot.user"
  };
})();
