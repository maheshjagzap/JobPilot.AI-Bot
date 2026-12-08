(function () {
  "use strict";
  var J = window.JobApply;
  var list = document.getElementById("template-list");
  var templates = [];
  var form = document.getElementById("template-form");
  function idOf(item) { return J.value(item, ["id", "templateId"], null); }
  function isDefault(item) {
    var value = J.value(item, ["isDefault", "default"], false);
    return value === true || value === 1 || value === "true";
  }
  function templateBody(item) { return J.value(item, ["universalMessage", "body", "message"], ""); }
  function render() {
    if (!templates.length) {
      list.innerHTML = '<div class="empty-state"><div class="empty-icon">✉</div><h3>No saved templates</h3><p>Create a template with the message you want to send.</p></div>';
      return;
    }
    list.innerHTML = templates.map(function (item) {
      var id = idOf(item);
      var name = J.value(item, ["name", "templateName"], "Email template");
      var defaultTag = isDefault(item) ? '<span class="badge">DEFAULT</span>' : "";
      return '<article class="file-card"><span class="empty-icon">✉</span><span class="list-row-main"><b>' + J.escape(name) +
        '</b><small>' + J.escape(J.value(item, ["subjectTemplate"], "No subject template")) + '</small></span>' + defaultTag +
        '<div class="row-actions">' + (id !== null ? '<button class="button button-secondary button-small" data-template-edit="' + J.escape(id) +
        '">Edit</button>' + (!isDefault(item) ? '<button class="button button-secondary button-small" data-template-default="' + J.escape(id) + '">Set default</button>' : '') +
        '<button class="button button-danger button-small" data-template-delete="' + J.escape(id) + '">Delete</button>' : '') + '</div></article>';
    }).join("");
  }
  function load() {
    list.innerHTML = '<div class="loading">Loading templates…</div>';
    J.api("/api/emailtemplate").then(function (data) {
      templates = J.list(data);
      render();
    }).catch(function (error) {
      list.innerHTML = '<div class="empty-state"><h3>Could not load templates</h3><p>' + J.escape(error.message) + '</p><button class="button button-secondary button-small" id="retry-templates">Try again</button></div>';
      document.getElementById("retry-templates").addEventListener("click", load);
    });
  }
  function dataFromForm() {
    return {
      templateName: form.elements.name.value.trim(),
      subjectTemplate: form.elements.subject.value,
      universalMessage: form.elements.body.value
    };
  }
  function showPlaceholders() {
    var tokens = form.elements.body.value.match(/\{\{\s*[^{}]+\s*\}\}|\{[^{}]+\}/g) || [];
    tokens = tokens.filter(function (token, index) { return tokens.indexOf(token) === index; });
    document.getElementById("template-placeholders").textContent = tokens.length
      ? "Detected tokens: " + tokens.join(", ") + ". These are sent unchanged; their meaning and substitution support are determined by your backend."
      : "";
  }
  function resetEditor() {
    form.reset();
    form.elements.id.value = "";
    document.getElementById("template-form-title").textContent = "Create a template";
  }
  document.getElementById("preview-template").addEventListener("click", function () {
    var subject = form.elements.subject.value;
    var body = form.elements.body.value;
    document.getElementById("template-preview").textContent = (subject ? "Subject: " + subject + "\n\n" : "") + body;
  });
  form.elements.body.addEventListener("input", showPlaceholders);
  form.addEventListener("submit", function (event) {
    event.preventDefault();
    if (!form.reportValidity()) return;
    var id = form.elements.id.value;
    var button = form.querySelector('[type="submit"]');
    button.disabled = true;
    J.json(id ? "/api/emailtemplate/" + encodeURIComponent(id) : "/api/emailtemplate", id ? "PUT" : "POST", dataFromForm())
      .then(function () {
        J.toast(id ? "Template updated." : "Template saved.", "success");
        resetEditor();
        load();
      }).catch(function (error) { J.toast(error.message, "error"); })
      .finally(function () { button.disabled = false; });
  });
  list.addEventListener("click", function (event) {
    var edit = event.target.closest("[data-template-edit]");
    var setDefault = event.target.closest("[data-template-default]");
    var remove = event.target.closest("[data-template-delete]");
    if (edit) {
      edit.disabled = true;
      var id = edit.dataset.templateEdit;
      J.api("/api/emailtemplate/" + encodeURIComponent(id)).then(function (data) {
        var item = data && data.data && typeof data.data === "object" ? data.data : data;
        form.elements.id.value = id;
        form.elements.name.value = J.value(item, ["name", "templateName"], "");
        form.elements.subject.value = J.value(item, ["subjectTemplate"], "");
        form.elements.body.value = templateBody(item);
        showPlaceholders();
        document.getElementById("template-form-title").textContent = "Edit template";
        form.scrollIntoView({behavior: "smooth", block: "start"});
      }).catch(function (error) { J.toast(error.message, "error"); })
        .finally(function () { edit.disabled = false; });
    } else if (setDefault) {
      setDefault.disabled = true;
      J.api("/api/emailtemplate/" + encodeURIComponent(setDefault.dataset.templateDefault) + "/set-default", {method: "PUT"})
        .then(function () { J.toast("Default template updated.", "success"); load(); })
        .catch(function (error) { J.toast(error.message, "error"); setDefault.disabled = false; });
    } else if (remove) {
      if (!window.confirm("Delete this email template? This action cannot be undone.")) return;
      remove.disabled = true;
      J.api("/api/emailtemplate/" + encodeURIComponent(remove.dataset.templateDelete), {method: "DELETE"})
        .then(function (result) { J.toast(J.value(result, ["message"], "Template deleted or deactivated."), "success"); load(); })
        .catch(function (error) { J.toast(error.message, "error"); remove.disabled = false; });
    }
  });
  document.getElementById("refresh-templates").addEventListener("click", load);
  load();
})();
