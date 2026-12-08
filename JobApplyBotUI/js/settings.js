(function () {
  "use strict";
  var J = window.JobApply;

  // ── Profile info ──────────────────────────────────────────────────────
  try {
    var sessionUser = sessionStorage.getItem(window.JobApplyConfig.userStorageKey);
    var user = sessionUser ? JSON.parse(sessionUser) : null;
    var name  = user ? J.value(user, ["name", "fullName"], "") : "";
    var email = user ? J.value(user, ["email", "userName"], "") : "";
    document.getElementById("profile-info").textContent =
      [name, email].filter(Boolean).join(" · ") || "Sign in to see your profile.";
  } catch (e) {
    document.getElementById("profile-info").textContent = "Profile not available.";
  }

  // ── API URL form ──────────────────────────────────────────────────────
  var apiForm   = document.getElementById("api-settings-form");
  var apiInput  = document.getElementById("api-base-url");
  var apiStatus = document.getElementById("api-status");
  apiInput.value = J.getBaseUrl();
  apiForm.addEventListener("submit", function (e) {
    e.preventDefault();
    if (!apiForm.reportValidity()) return;
    var value = apiInput.value.trim().replace(/\/+$/, "");
    try {
      var parsed = new URL(value);
      if (parsed.protocol !== "http:" && parsed.protocol !== "https:")
        throw new Error("Use an HTTP or HTTPS URL.");
      J.setBaseUrl(value);
    } catch (err) {
      J.toast(err.message || "Enter a valid URL.", "error");
      return;
    }
    apiStatus.textContent = "Checking…";
    var btn = apiForm.querySelector('[type="submit"]');
    btn.disabled = true;
    J.api("/api/dashboard/stats")
      .then(function () {
        apiStatus.textContent = "Connected";
        J.toast("API URL saved and reachable.", "success");
      })
      .catch(function (err) {
        apiStatus.textContent = "Saved (not reachable)";
        J.toast("API URL saved. " + err.message, "error");
      })
      .finally(function () { btn.disabled = false; });
  });

  // ── SMTP settings ─────────────────────────────────────────────────────
  var smtpCurrent  = document.getElementById("smtp-current");
  var smtpStatus   = document.getElementById("smtp-status");
  var smtpForm     = document.getElementById("smtp-form");
  var existingSmtp = null;   // holds the loaded settings object

  function renderSmtpCurrent(data) {
    var s = data && data.data ? data.data : data;
    existingSmtp = s;
    var configured = J.value(s, ["isConfigured"], false) === true;
    if (!configured) {
      smtpCurrent.innerHTML =
        '<span class="status status-failed">Not configured</span> ' +
        'Fill in the form below to set up your email account. ' +
        'Emails cannot be sent until you save your Gmail credentials.';
      document.getElementById("smtp-delete-btn").style.display = "none";
      return;
    }
    smtpCurrent.innerHTML =
      '<span class="status status-sent">Configured</span> ' +
      '<b>' + J.escape(J.value(s, ["fromName"], "")) + '</b> ' +
      '&lt;' + J.escape(J.value(s, ["fromEmail"], "")) + '&gt; · ' +
      J.escape(J.value(s, ["passwordHint"], "")) + ' · ' +
      'Updated ' + new Date(J.value(s, ["updatedAt"], new Date())).toLocaleDateString();
    // Pre-fill name and email; leave password blank
    document.getElementById("smtp-from-name").value  = J.value(s, ["fromName"], "");
    document.getElementById("smtp-from-email").value = J.value(s, ["fromEmail"], "");
    document.getElementById("smtp-host").value        = J.value(s, ["smtpHost"], "smtp.gmail.com");
    document.getElementById("smtp-port").value        = J.value(s, ["smtpPort"], 587);
    document.getElementById("smtp-delete-btn").style.display = "";
  }

  function loadSmtp() {
    smtpCurrent.textContent = "Loading…";
    J.api("/api/smtp-settings")
      .then(renderSmtpCurrent)
      .catch(function (err) {
        smtpCurrent.textContent = "Could not load SMTP settings: " + err.message;
      });
  }

  // Show / hide password
  document.getElementById("toggle-password").addEventListener("click", function () {
    var input = document.getElementById("smtp-password");
    var showing = input.type === "text";
    input.type = showing ? "password" : "text";
    this.textContent = showing ? "Show" : "Hide";
  });

  // Save
  smtpForm.addEventListener("submit", function (e) {
    e.preventDefault();
    var fromName  = document.getElementById("smtp-from-name").value.trim();
    var fromEmail = document.getElementById("smtp-from-email").value.trim();
    var password  = document.getElementById("smtp-password").value;
    var host      = document.getElementById("smtp-host").value.trim();
    var port      = parseInt(document.getElementById("smtp-port").value, 10);

    // If editing and no new password entered, we need the old one already saved
    var isEdit = existingSmtp && J.value(existingSmtp, ["isConfigured"], false) === true;
    if (!isEdit && !password) {
      J.toast("Enter your Gmail app password.", "error");
      document.getElementById("smtp-password").focus();
      return;
    }
    // If editing and password left blank, send a placeholder so backend keeps the existing one
    // We actually re-use the SAVE endpoint — if no password, tell the user
    if (isEdit && !password) {
      J.toast("Enter your app password again to confirm changes (we never store it in plain text).", "error");
      document.getElementById("smtp-password").focus();
      return;
    }

    var btn = document.getElementById("smtp-save-btn");
    btn.disabled = true; btn.textContent = "Saving…";
    smtpStatus.textContent = "";

    J.json("/api/smtp-settings", "POST", {
      fromName:   fromName,
      fromEmail:  fromEmail,
      appPassword: password,
      smtpHost:   host,
      smtpPort:   port
    }).then(function (data) {
      J.toast("Email account saved.", "success");
      smtpStatus.textContent = "";
      document.getElementById("smtp-password").value = "";
      renderSmtpCurrent(data);
    }).catch(function (err) {
      smtpStatus.textContent = err.message;
      J.toast(err.message, "error");
    }).finally(function () {
      btn.disabled = false; btn.textContent = "Save email account";
    });
  });

  // Test
  document.getElementById("smtp-test-btn").addEventListener("click", function () {
    var btn = this;
    btn.disabled = true; btn.textContent = "Sending test…";
    smtpStatus.textContent = "";
    J.api("/api/smtp-settings/test", { method: "POST" })
      .then(function (data) {
        var msg = J.value(data, ["message"], "Test email sent.");
        smtpStatus.textContent = msg;
        J.toast(msg, "success");
      })
      .catch(function (err) {
        smtpStatus.textContent = err.message;
        J.toast(err.message, "error");
      })
      .finally(function () {
        btn.disabled = false; btn.textContent = "Send test email";
      });
  });

  // Remove
  document.getElementById("smtp-delete-btn").addEventListener("click", function () {
    if (!window.confirm("Remove your saved SMTP credentials? Emails cannot be sent until you add them again.")) return;
    var btn = this;
    btn.disabled = true;
    J.api("/api/smtp-settings", { method: "DELETE" })
      .then(function () {
        J.toast("SMTP credentials removed.", "success");
        document.getElementById("smtp-from-name").value  = "";
        document.getElementById("smtp-from-email").value = "";
        document.getElementById("smtp-password").value   = "";
        loadSmtp();
      })
      .catch(function (err) { J.toast(err.message, "error"); })
      .finally(function () { btn.disabled = false; });
  });

  // ── Sign out ──────────────────────────────────────────────────────────
  function signOut() {
    if (window.confirm("Sign out of JobApplyBot?")) J.signOut();
  }
  document.getElementById("settings-logout").addEventListener("click", signOut);
  document.getElementById("settings-clear-session").addEventListener("click", signOut);

  // ── Init ──────────────────────────────────────────────────────────────
  loadSmtp();
})();
