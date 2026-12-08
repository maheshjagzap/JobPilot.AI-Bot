(function () {
  "use strict";
  var J = window.JobApply;
  var resumes = [];
  var list = document.getElementById("resume-list");
  var fileInput = document.getElementById("resume-file");
  function idOf(item) { return J.value(item, ["id", "resumeId"], null); }
  function flag(item, names) {
    var value = J.value(item, names, null);
    if (value === null) return null;
    return value === true || value === 1 || value === "true";
  }
  function render() {
    if (!resumes.length) {
      list.innerHTML = '<div class="empty-state"><div class="empty-icon">▤</div><h3>No resumes yet</h3><p>Choose a PDF or DOCX resume above to add your first file.</p></div>';
      return;
    }
    list.innerHTML = resumes.map(function (resume) {
      var id = idOf(resume);
      var name = J.value(resume, ["fileName", "originalFileName", "name"], "Resume");
      var isDefault = flag(resume, ["isDefault", "default"]);
      var active = flag(resume, ["isActive", "active"]);
      var uploaded = J.value(resume, ["uploadDate", "uploadedAt", "createdAt"], null);
      var date = uploaded && !isNaN(new Date(uploaded).getTime()) ? new Date(uploaded).toLocaleDateString() : "Date not provided";
      var buttons = id !== null ? '<button class="button button-secondary button-small" data-resume-action="details" data-id="' + J.escape(id) + '">Details</button>' : "";
      buttons += '<a class="button button-secondary button-small" href="resume-analysis.html?id=' + encodeURIComponent(id || "") + '">Analyze</a>';
      if (!isDefault && id !== null) buttons += '<button class="button button-secondary button-small" data-resume-action="default" data-id="' + J.escape(id) + '">Set default</button>';
      if (id !== null)       buttons += '<button class="button button-secondary button-small" data-resume-action="toggle" data-active="' + String(active) + '" data-id="' + J.escape(id) + '">' + (active === true ? "Deactivate" : "Activate") + '</button>';
      if (id !== null) buttons += '<button class="button button-danger button-small" data-resume-action="delete" data-id="' + J.escape(id) + '">Delete</button>';
      return '<article class="file-card"><span class="resume-symbol">FILE</span><span class="list-row-main"><b>' + J.escape(name) +
        '</b><small>Uploaded ' + J.escape(date) + '</small></span>' + (isDefault ? '<span class="badge">DEFAULT</span>' : '') +
        '<span class="status ' + (active === null ? "" : active ? "status-active" : "status-inactive") + '">' + (active === null ? "Status unavailable" : active ? "Active" : "Inactive") +
        '</span><div class="row-actions">' + buttons + '</div></article>';
    }).join("");
  }
  function load() {
    list.innerHTML = '<div class="loading">Loading resumes…</div>';
    J.api("/api/resume").then(function (data) {
      resumes = J.list(data);
      render();
    }).catch(function (error) {
      list.innerHTML = '<div class="empty-state"><h3>Could not load resumes</h3><p>' + J.escape(error.message) + '</p><button class="button button-secondary button-small" id="retry-resumes">Try again</button></div>';
      document.getElementById("retry-resumes").addEventListener("click", load);
    });
  }
  fileInput.addEventListener("change", function () {
    var file = fileInput.files && fileInput.files[0];
    document.getElementById("upload-file-name").textContent = file ? file.name : "No file selected";
    if (!file) return;
    var allowed = /\.(pdf|docx)$/i.test(file.name);
    if (!allowed) {
      J.toast("Choose a PDF or DOCX file.", "error");
      fileInput.value = "";
      document.getElementById("upload-file-name").textContent = "No file selected";
      return;
    }
    var data = new FormData();
    data.append("file", file);
    fileInput.disabled = true;
    J.api("/api/resume/upload", {method: "POST", body: data}).then(function () {
      J.toast("Resume uploaded.", "success");
      fileInput.value = "";
      document.getElementById("upload-file-name").textContent = "No file selected";
      load();
    }).catch(function (error) {
      J.toast(error.message, "error");
    }).finally(function () { fileInput.disabled = false; });
  });
  document.getElementById("refresh-resumes").addEventListener("click", load);
  list.addEventListener("click", function (event) {
    var button = event.target.closest("[data-resume-action]");
    if (!button) return;
    var id = encodeURIComponent(button.dataset.id);
    var action = button.dataset.resumeAction;
    if (action === "details") {
      button.disabled = true;
      J.api("/api/resume/" + id).then(function (data) {
        var item = data && data.data && typeof data.data === "object" ? data.data : data;
        var fields = [
          ["File name", J.value(item, ["fileName", "originalFileName", "name"], "—")],
          ["Uploaded", J.value(item, ["uploadDate", "uploadedAt", "createdAt"], "—")],
          ["Status", flag(item, ["isActive", "active"]) === null ? "Not provided" : flag(item, ["isActive", "active"]) ? "Active" : "Inactive"],
          ["Default resume", flag(item, ["isDefault", "default"]) ? "Yes" : "No"]
        ];
        document.getElementById("resume-detail-content").innerHTML = fields.map(function (entry) {
          return '<p><b>' + entry[0] + '</b><br>' + J.escape(entry[1]) + '</p>';
        }).join("");
        J.modal(document.getElementById("resume-detail-modal"));
      }).catch(function (error) { J.toast(error.message, "error"); })
        .finally(function () { button.disabled = false; });
      return;
    }
    var method = "PUT";
    var path = "/api/resume/" + id;
    if (action === "default") path += "/set-default";
    if (action === "toggle") path += button.dataset.active === "true" ? "/deactivate" : "/activate";
    if (action === "delete") {
      if (!window.confirm("Delete this resume? This action cannot be undone.")) return;
      method = "DELETE";
    }
    button.disabled = true;
    J.api(path, {method: method}).then(function () {
      J.toast(action === "delete" ? "Resume deleted." : "Resume updated.", "success");
      load();
    }).catch(function (error) { J.toast(error.message, "error"); button.disabled = false; });
  });
  load();
})();
