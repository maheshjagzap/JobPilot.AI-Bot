(function () {
  "use strict";
  var J = window.JobApply;
  var EMAIL_RE = /^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$/;
  var defaultResume   = null;
  var defaultTemplate = null;
  var currentBatchId  = null;
  var pollTimer       = null;
  var emails          = [];   // unique, ordered list for this session

  // ── Helpers ──────────────────────────────────────────────────────────
  function tokenize(raw) {
    // Split on whitespace, commas, semicolons — handles all paste formats
    return String(raw || "").split(/[\s,;]+/).map(function (s) { return s.trim(); }).filter(Boolean);
  }

  // ── Render list ──────────────────────────────────────────────────────
  function renderList() {
    var host  = document.getElementById("quick-email-list");
    var count = document.getElementById("quick-email-count");
    if (!emails.length) {
      host.innerHTML = '<p class="muted" style="padding:12px 0">No addresses added yet. Use the input above or paste a list.</p>';
      count.textContent = "No addresses added yet.";
      return;
    }
    host.innerHTML = emails.map(function (email, index) {
      return '<div class="quick-email-row">' +
        '<b>' + J.escape(email) + '</b>' +
        '<button class="remove-email" type="button" data-idx="' + index + '" aria-label="Remove">×</button>' +
        '</div>';
    }).join("");
    count.textContent = emails.length + " recipient(s) in the list.";
  }

  // ── Add single ───────────────────────────────────────────────────────
  function addOne(value) {
    value = (value || "").trim();
    if (!value) return;
    if (!EMAIL_RE.test(value)) {
      J.toast(value + " is not a valid email address.", "error");
      return;
    }
    var key = value.toLowerCase();
    if (emails.some(function (e) { return e.toLowerCase() === key; })) {
      J.toast(value + " is already in the list.", "error");
      return;
    }
    emails.push(value);
    renderList();
  }

  // ── Add many (paste) ─────────────────────────────────────────────────
  function addMany(raw) {
    var tokens  = tokenize(raw);
    if (!tokens.length) {
      J.toast("Nothing to add — paste some email addresses first.", "error");
      return;
    }
    var added    = 0;
    var invalid  = [];
    var dupes    = 0;
    tokens.forEach(function (token) {
      if (!EMAIL_RE.test(token)) { invalid.push(token); return; }
      var key = token.toLowerCase();
      if (emails.some(function (e) { return e.toLowerCase() === key; })) { dupes++; return; }
      emails.push(token);
      added++;
    });
    renderList();
    var parts = [];
    if (added)   parts.push(added + " added");
    if (dupes)   parts.push(dupes + " duplicate(s) skipped");
    if (invalid.length) parts.push(invalid.length + " invalid: " + invalid.join(", "));
    J.toast(parts.join(" · "), added ? "success" : "error");
    // Clear the textarea after a successful add
    if (added) document.getElementById("quick-paste-input").value = "";
  }

  // ── Bind add controls ────────────────────────────────────────────────
  document.getElementById("quick-add-email").addEventListener("click", function () {
    var input = document.getElementById("quick-email-input");
    addOne(input.value);
    input.value = "";
    input.focus();
  });
  document.getElementById("quick-email-input").addEventListener("keydown", function (e) {
    if (e.key === "Enter") {
      e.preventDefault();
      var input = document.getElementById("quick-email-input");
      addOne(input.value);
      input.value = "";
    }
  });
  document.getElementById("quick-add-all").addEventListener("click", function () {
    addMany(document.getElementById("quick-paste-input").value);
  });

  // ── Remove / clear ───────────────────────────────────────────────────
  document.getElementById("quick-email-list").addEventListener("click", function (e) {
    var btn = e.target.closest("[data-idx]");
    if (!btn) return;
    emails.splice(Number(btn.dataset.idx), 1);
    renderList();
  });
  document.getElementById("quick-clear-list").addEventListener("click", function () {
    if (!emails.length) return;
    emails = [];
    renderList();
    J.toast("List cleared.");
  });

  // ── Load defaults ────────────────────────────────────────────────────
  function loadDefaults() {
    J.api("/api/resume").then(function (data) {
      var list = J.list(data).filter(function (r) { return J.value(r, ["isActive"], true) === true; });
      defaultResume = list.filter(function (r) { return J.value(r, ["isDefault"], false) === true; })[0] || null;
      var host = document.getElementById("quick-resume");
      if (!defaultResume) {
        host.innerHTML = '<div class="empty-state"><h3>No default resume</h3>' +
          '<p>Upload a resume and set it as default first.</p>' +
          '<a class="button button-secondary button-small" href="resumes.html">Go to My Resumes</a></div>';
      } else {
        host.innerHTML = '<p><b>Resume:</b> ' + J.escape(J.value(defaultResume, ["fileName"], "—")) +
          ' <span class="badge">DEFAULT</span></p>' +
          '<p class="muted">This file is attached automatically to every email.</p>';
      }
    }).catch(function (err) {
      document.getElementById("quick-resume").innerHTML = '<p class="muted">' + J.escape(err.message) + '</p>';
    });

    J.api("/api/emailtemplate").then(function (data) {
      var list = J.list(data).filter(function (t) { return J.value(t, ["isActive"], true) === true; });
      defaultTemplate = list.filter(function (t) { return J.value(t, ["isDefault"], false) === true; })[0] || null;
      var host = document.getElementById("quick-template");
      if (!defaultTemplate) {
        host.innerHTML = '<div class="empty-state"><h3>No default email template</h3>' +
          '<p>Create a template and set it as default first.</p>' +
          '<a class="button button-secondary button-small" href="email-templates.html">Go to Email Templates</a></div>';
      } else {
        var subject = J.value(defaultTemplate, ["subjectTemplate", "subject"], "");
        var message = J.value(defaultTemplate, ["universalMessage", "message"], "");
        host.innerHTML =
          '<p><b>Template:</b> ' + J.escape(J.value(defaultTemplate, ["templateName", "name"], "—")) +
          ' <span class="badge">DEFAULT</span></p>' +
          '<p><b>Subject:</b> ' + (subject
            ? J.escape(subject)
            : '<span class="muted">Generic subject generated by backend</span>') + '</p>' +
          '<p><b>Message (sent exactly as saved):</b></p>' +
          '<div class="template-preview">' +
          (message ? J.escape(message) : '<span class="muted">No message saved.</span>') +
          '</div>';
      }
    }).catch(function (err) {
      document.getElementById("quick-template").innerHTML = '<p class="muted">' + J.escape(err.message) + '</p>';
    });
  }

  // ── Status display ───────────────────────────────────────────────────
  function statusClass(s) {
    s = String(s || "").toLowerCase();
    if (s === "sent")       return "status status-sent";
    if (s === "pending")    return "status status-pending";
    if (s === "processing") return "status status-processing";
    if (s === "failed")     return "status status-failed";
    return "status";
  }

  function renderStatus(data) {
    var p        = data && data.data && typeof data.data === "object" ? data.data : data;
    var finished = J.value(p, ["isFinished"], false) === true;
    var host     = document.getElementById("quick-status");
    host.className = finished ? "quick-summary" : "quick-summary muted";
    host.innerHTML =
      "<b>Total: "      + J.escape(J.value(p, ["total"],      0)) + "</b>" +
      "<b>Pending: "    + J.escape(J.value(p, ["pending"],    0)) + "</b>" +
      "<b>Processing: " + J.escape(J.value(p, ["processing"], 0)) + "</b>" +
      "<b>Sent: "       + J.escape(J.value(p, ["sent"],       0)) + "</b>" +
      "<b>Failed: "     + J.escape(J.value(p, ["failed"],     0)) + "</b>" +
      (finished ? " <b>✓ Batch finished.</b>" : " <b>Sending…</b>");

    var recipients = J.list(J.value(p, ["recipients"], null));
    var tableHost  = document.getElementById("quick-recipients");
    if (!recipients.length) { tableHost.innerHTML = ""; return; }
    tableHost.innerHTML =
      '<table class="data-table"><thead><tr><th>Email</th><th>Status</th><th>Detail</th><th>Sent date</th></tr></thead><tbody>' +
      recipients.map(function (r) {
        var sent  = J.value(r, ["sentAt", "sentDate"], null);
        var date  = sent && !isNaN(new Date(sent).getTime()) ? new Date(sent).toLocaleString() : "—";
        var error = J.value(r, ["errorMessage", "error"], null);
        return '<tr>' +
          '<td>' + J.escape(J.value(r, ["email", "recipientEmail"], "—")) + '</td>' +
          '<td><span class="' + statusClass(J.value(r, ["status"], "")) + '">' + J.escape(J.value(r, ["status"], "—")) + '</span></td>' +
          '<td>' + (error ? J.escape(error) : "—") + '</td>' +
          '<td>' + J.escape(date) + '</td>' +
          '</tr>';
      }).join("") +
      '</tbody></table>' +
      '<p class="table-hint">Swipe horizontally to see all columns.</p>';
  }

  function pollStatus() {
    if (!currentBatchId) return;
    J.api("/api/application/quick-send/status/" + encodeURIComponent(currentBatchId))
      .then(function (data) {
        renderStatus(data);
        var p = data && data.data && typeof data.data === "object" ? data.data : data;
        if (J.value(p, ["isFinished"], false) === true) {
          window.clearInterval(pollTimer);
          pollTimer = null;
          J.toast("Batch finished — check the status table below.", "success");
        }
      })
      .catch(function (err) {
        J.toast(err.message, "error");
        window.clearInterval(pollTimer);
        pollTimer = null;
      });
  }

  function startPolling() {
    if (pollTimer) window.clearInterval(pollTimer);
    pollStatus();
    pollTimer = window.setInterval(pollStatus, 2000);
  }

  // ── Send ─────────────────────────────────────────────────────────────
  document.getElementById("send-application-email").addEventListener("click", function () {
    if (!emails.length) {
      J.toast("Add at least one email address to the list first.", "error");
      document.getElementById("quick-email-input").focus();
      return;
    }
    if (!defaultResume) {
      J.toast("No default resume. Upload one and set it as default first.", "error");
      return;
    }
    if (!defaultTemplate) {
      J.toast("No default email template. Create one and set it as default first.", "error");
      return;
    }
    document.getElementById("quick-confirm-text").innerHTML =
      "Sending your application email to <b>" + emails.length + " recipient(s)</b> " +
      "with <b>" + J.escape(J.value(defaultResume, ["fileName"], "default resume")) + "</b> attached " +
      "and your saved universal message.<br><br>" +
      "<b>Recipients:</b><br>" +
      emails.map(function (e) { return J.escape(e); }).join("<br>");
    J.modal(document.getElementById("quick-confirm-modal"));
  });

  document.getElementById("quick-confirm-send").addEventListener("click", function (e) {
    var button = e.currentTarget;
    if (!emails.length) { J.closeModal(document.getElementById("quick-confirm-modal")); return; }
    button.disabled    = true;
    button.textContent = "Sending…";
    J.json("/api/application/quick-send", "POST", { emailAddresses: emails.slice() })
      .then(function (data) {
        var p = data && data.data && typeof data.data === "object" ? data.data : data;
        J.closeModal(document.getElementById("quick-confirm-modal"));
        var created = J.value(p, ["created"], 0);
        var skipped = J.value(p, ["skipped"], 0);
        var invalid = J.value(p, ["invalidEmails"], []);
        J.toast(
          created + " email(s) queued" +
          (skipped ? ", " + skipped + " skipped (already sent)" : "") +
          (invalid.length ? ", " + invalid.length + " invalid ignored" : "") + ".",
          "success"
        );
        currentBatchId = J.value(p, ["batchId"], null);
        if (currentBatchId) {
          document.getElementById("quick-status").textContent = "Sending started…";
          startPolling();
        }
      })
      .catch(function (err) { J.toast(err.message, "error"); })
      .finally(function () {
        button.disabled    = false;
        button.textContent = "Confirm and send";
      });
  });

  // ── Stop / refresh ───────────────────────────────────────────────────
  document.getElementById("stop-quick-sending").addEventListener("click", function (e) {
    var button  = e.currentTarget;
    button.disabled = true;
    J.api("/api/application/stop", { method: "POST" })
      .then(function (data) {
        document.getElementById("quick-status").textContent =
          J.value(data, ["message"], "Stop request sent.");
        J.toast("Stop request sent.", "success");
        if (pollTimer) { window.clearInterval(pollTimer); pollTimer = null; }
        pollStatus();
      })
      .catch(function (err) { J.toast(err.message, "error"); })
      .finally(function () { button.disabled = false; });
  });

  document.getElementById("refresh-quick-status").addEventListener("click", function () {
    if (!currentBatchId) {
      J.toast("No batch started in this session yet.");
      return;
    }
    startPolling();
  });

  // ── Init ─────────────────────────────────────────────────────────────
  renderList();
  loadDefaults();
})();
