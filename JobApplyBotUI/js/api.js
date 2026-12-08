(function () {
  "use strict";
  var config = window.JobApplyConfig;
  var links = [
    ["dashboard.html", "Dashboard", "⌂"],
    ["resumes.html", "My Resumes", "▤"],
    ["resume-analysis.html", "Resume Checker", "⌕"],
    ["recruiters.html", "Recruiters", "♙"],
    ["email-templates.html", "Email Templates", "✉"],
    ["quick-email.html", "Quick Email", "⚡"],
    ["applications.html", "Applications", "↗"],
    ["settings.html", "Settings", "⚙"]
  ];

  function readStorage(key) {
    try { return window.sessionStorage.getItem(key); }
    catch (error) { console.warn("Session storage is unavailable.", error); return null; }
  }
  function writeStorage(key, value) {
    try {
      if (value === null) window.sessionStorage.removeItem(key);
      else window.sessionStorage.setItem(key, value);
    } catch (error) {
      throw new Error("This browser could not store your session. Check browser privacy settings.");
    }
  }
  function escapeHtml(value) {
    return String(value == null ? "" : value).replace(/[&<>"']/g, function (char) {
      return {"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[char];
    });
  }
  function valueOf(object, names, fallback) {
    if (!object || typeof object !== "object") return fallback;
    for (var i = 0; i < names.length; i += 1) {
      if (object[names[i]] !== undefined && object[names[i]] !== null) return object[names[i]];
    }
    return fallback;
  }
  function normalizeList(payload) {
    if (Array.isArray(payload)) return payload;
    if (payload && typeof payload === "object") {
      var keys = ["items", "data", "results", "resumes", "recruiters", "templates", "applications", "emailTemplates", "emailLogs", "addedRecruiters"];
      for (var i = 0; i < keys.length; i += 1) {
        if (Array.isArray(payload[keys[i]])) return payload[keys[i]];
        if (payload[keys[i]] && Array.isArray(payload[keys[i]].items)) return payload[keys[i]].items;
      }
    }
    if (payload === null || payload === undefined) return [];
    throw new Error("The API response did not contain a list. Confirm the endpoint response contract.");
  }
  function toast(message, type) {
    var region = document.getElementById("toast-region");
    if (!region) return;
    var item = document.createElement("div");
    item.className = "toast " + (type || "");
    item.setAttribute("role", "status");
    item.textContent = message;
    region.appendChild(item);
    window.setTimeout(function () { item.remove(); }, 5000);
  }
  function baseUrl() {
    return (config.apiBaseUrl || "").replace(/\/+$/, "");
  }
  function apiUrl(path) {
    var root = baseUrl();
    if (!root) throw new Error("Backend API URL is not configured. Add it in Settings before connecting.");
    return root + path;
  }
  function parseResponse(response) {
    return response.text().then(function (text) {
      var body = null;
      if (text) {
        try { body = JSON.parse(text); }
        catch (error) { body = text; }
      }
      if (!response.ok) {
        var message = body && typeof body === "object"
          ? valueOf(body, ["message", "error", "title", "detail"], "Request failed (" + response.status + ").")
          : (typeof body === "string" && body ? body : "Request failed (" + response.status + ").");
        var requestError = new Error(message);
        requestError.status = response.status;
        throw requestError;
      }
      return body;
    });
  }
  function request(path, options) {
    options = options || {};
    var headers = new Headers(options.headers || {});
    var url;
    try { url = apiUrl(path); }
    catch (error) { return Promise.reject(error); }
    var token = readStorage(config.tokenStorageKey);
    if (document.body.dataset.page !== "login" && !token) {
      return Promise.reject(new Error("Please sign in before accessing this page."));
    }
    if (token) headers.set("Authorization", "Bearer " + token);
    if (options.body && !(options.body instanceof FormData) && !headers.has("Content-Type")) {
      headers.set("Content-Type", "application/json");
    }
    return fetch(url, {
      method: options.method || "GET",
      headers: headers,
      body: options.body,
      credentials: "omit"
    }).then(function (response) {
      if (response.status === 401 && document.body.dataset.page !== "login") {
        clearSession();
        window.location.href = "login.html";
        throw new Error("Your session expired. Please sign in again.");
      }
      return parseResponse(response);
    }).catch(function (error) {
      if (error instanceof TypeError) {
        throw new Error("Could not reach the backend API. Check the API URL, server status, and CORS configuration.");
      }
      throw error;
    });
  }
  function jsonRequest(path, method, data) {
    return request(path, {method: method, body: JSON.stringify(data)});
  }
  function clearSession() {
    writeStorage(config.tokenStorageKey, null);
    writeStorage(config.userStorageKey, null);
  }
  function signOut() {
    clearSession();
    window.location.href = "login.html";
  }
  function openModal(element) {
    if (!element) return;
    element.classList.add("open");
    var focusable = element.querySelector("input:not([type=hidden]),textarea,select,button");
    if (focusable) focusable.focus();
  }
  function closeModal(element) {
    if (element) element.classList.remove("open");
  }
  function installShell() {
    var page = document.body.dataset.page;
    var sidebar = document.getElementById("sidebar");
    if (!sidebar) return;
    var nav = links.map(function (item) {
      var active = item[0] === page + ".html" || (page === "resume-analysis" && item[0] === "resume-analysis.html");
      return '<a class="side-link' + (active ? ' active' : '') + '" href="' + item[0] + '"' +
        (active ? ' aria-current="page"' : '') + '><span class="nav-icon" aria-hidden="true">' + item[2] +
        '</span><span>' + item[1] + '</span></a>';
    }).join("");
    sidebar.innerHTML = '<a class="brand" href="dashboard.html"><span class="brand-mark">J</span><span>JobApply<span class="brand-accent">Bot</span></span></a>' +
      '<div class="nav-label">WORKSPACE</div><nav class="side-nav" aria-label="Main navigation">' + nav + '</nav>' +
      '<div class="sidebar-bottom"><div class="sidebar-help"><b>Keep your search moving</b><p>Prepare thoughtfully before starting a send.</p><a href="applications.html">Go to applications →</a></div>' +
      '<button class="theme-row" type="button" data-theme-toggle aria-label="Toggle dark mode" title="Toggle dark mode"><span data-theme-glyph>🌙</span><span>Dark mode</span></button>' +
      '<div class="user-mini"><span class="avatar" data-user-initials>U</span><span><b data-user-name>My account</b><small>Personal workspace</small></span>' +
      '<button class="button button-quiet" data-sign-out aria-label="Sign out">↪</button></div></div>';
    var saved = readStorage(config.userStorageKey);
    var user = null;
    try { user = saved ? JSON.parse(saved) : null; } catch (error) { user = null; }
    var name = valueOf(user, ["name", "fullName", "email", "userName"], "My account");
    document.querySelectorAll("[data-user-name]").forEach(function (element) { element.textContent = name; });
    document.querySelectorAll("[data-user-initials]").forEach(function (element) {
      element.textContent = name === "My account" ? "U" : name.trim().charAt(0).toUpperCase();
    });
    document.querySelectorAll("[data-sign-out]").forEach(function (element) { element.addEventListener("click", signOut); });
    var toggle = document.querySelector("[data-menu-toggle]");
    var backdrop = document.getElementById("sidebar-backdrop");

    // ── Topbar theme toggle (visible on every app page) ──────────
    var topbarRight = document.querySelector(".topbar-right");
    if (topbarRight && !topbarRight.querySelector("[data-theme-toggle]")) {
      var themeButton = document.createElement("button");
      themeButton.className = "icon-button";
      themeButton.type = "button";
      themeButton.setAttribute("data-theme-toggle", "");
      themeButton.setAttribute("aria-label", "Toggle dark mode");
      themeButton.title = "Toggle dark mode";
      topbarRight.insertBefore(themeButton, topbarRight.firstChild);
    }
    // Sync every toggle button with the current theme
    if (window.JobApplyTheme) window.JobApplyTheme.apply(document.documentElement.dataset.theme || "light");

    function setMenu(open) {
      sidebar.classList.toggle("open", open);
      if (backdrop) backdrop.classList.toggle("open", open);
      if (toggle) toggle.setAttribute("aria-expanded", String(open));
    }
    if (toggle) toggle.addEventListener("click", function () { setMenu(!sidebar.classList.contains("open")); });
    if (backdrop) backdrop.addEventListener("click", function () { setMenu(false); });
    sidebar.querySelectorAll(".side-link").forEach(function (link) {
      link.addEventListener("click", function () { setMenu(false); });
    });
  }
  function initialize() {
    installShell();
    if (document.body.dataset.page !== "login" && !readStorage(config.tokenStorageKey)) {
      window.location.replace("login.html");
      return;
    }
    // ── Bind every theme toggle button (topbar, sidebar, login floating) ──
    document.querySelectorAll("[data-theme-toggle]").forEach(function (button) {
      button.addEventListener("click", function () {
        if (window.JobApplyTheme) window.JobApplyTheme.toggle();
      });
    });
    // Sync button labels with the current theme
    if (window.JobApplyTheme) window.JobApplyTheme.apply(document.documentElement.dataset.theme || "light");
    document.querySelectorAll("[data-modal-close]").forEach(function (button) {
      button.addEventListener("click", function () { closeModal(button.closest(".modal-backdrop")); });
    });
    document.querySelectorAll(".modal-backdrop").forEach(function (backdrop) {
      backdrop.addEventListener("click", function (event) {
        if (event.target === backdrop) closeModal(backdrop);
      });
    });
  }
  document.addEventListener("DOMContentLoaded", initialize);
  window.JobApply = {
    api: request,
    json: jsonRequest,
    escape: escapeHtml,
    value: valueOf,
    list: normalizeList,
    toast: toast,
    signOut: signOut,
    setToken: function (token) { writeStorage(config.tokenStorageKey, token); },
    setUser: function (user) { writeStorage(config.userStorageKey, JSON.stringify(user || {})); },
    getToken: function () { return readStorage(config.tokenStorageKey); },
    getBaseUrl: baseUrl,
    setBaseUrl: function (url) {
      var normalized = String(url || "").trim().replace(/\/+$/, "");
      try { window.localStorage.setItem(config.apiBaseUrlStorageKey, normalized); }
      catch (error) { throw new Error("Could not save the API URL in this browser."); }
      config.apiBaseUrl = normalized;
    },
    modal: openModal,
    closeModal: closeModal
  };
})();
