(function () {
  "use strict";
  var J = window.JobApply;
  var list = document.getElementById("recruiter-list");
  var recruiters = [];
  var editModal = document.getElementById("recruiter-modal");
  function idOf(item) { return J.value(item, ["id", "recruiterId"], null); }
  function activeOf(item) {
    var active = J.value(item, ["isActive", "active"], false);
    return active === true || active === 1 || active === "true";
  }
  function render() {
    var query = document.getElementById("recruiter-search").value.trim().toLowerCase();
    var filter = document.getElementById("recruiter-filter").value;
    var filtered = recruiters.filter(function (item) {
      var active = activeOf(item);
      var text = [J.value(item, ["name", "recruiterName"], ""), J.value(item, ["email"], ""),
        J.value(item, ["companyName", "company"], ""), J.value(item, ["jobTitle", "position"], "")].join(" ").toLowerCase();
      return (!query || text.indexOf(query) !== -1) && (!filter || (filter === "active") === active);
    });
    if (!filtered.length) {
      list.innerHTML = '<div class="empty-state"><div class="empty-icon">♙</div><h3>No matching recruiters</h3><p>Add a contact or adjust your search and status filter.</p></div>';
      return;
    }
    list.innerHTML = filtered.map(function (item) {
      var id = idOf(item);
      var name = J.value(item, ["name", "recruiterName"], "Recruiter");
      var email = J.value(item, ["email"], "Email not provided");
      var company = J.value(item, ["companyName", "company"], "");
      var title = J.value(item, ["jobTitle", "position"], "");
      return '<article class="file-card"><span class="avatar">' + J.escape(String(name).charAt(0).toUpperCase()) +
        '</span><span class="list-row-main"><b>' + J.escape(name) + '</b><small>' + J.escape(email) +
        (company ? ' · ' + J.escape(company) : '') + (title ? ' · ' + J.escape(title) : '') + '</small></span>' +
        '<span class="status ' + (J.value(item, ["isActive", "active"], null) === null ? "" : activeOf(item) ? "status-active" : "status-inactive") + '">' + (J.value(item, ["isActive", "active"], null) === null ? "Status unavailable" : activeOf(item) ? "Active" : "Inactive") +
        '</span><div class="row-actions">' + (id !== null ? '<button class="button button-secondary button-small" data-edit="' + J.escape(id) + '">Edit</button><button class="button button-danger button-small" data-delete="' + J.escape(id) + '">Delete</button>' : '') + '</div></article>';
    }).join("");
  }
  function load() {
    list.innerHTML = '<div class="loading">Loading recruiters…</div>';
    J.api("/api/recruiter").then(function (data) {
      recruiters = J.list(data);
      render();
    }).catch(function (error) {
      list.innerHTML = '<div class="empty-state"><h3>Could not load recruiters</h3><p>' + J.escape(error.message) + '</p><button class="button button-secondary button-small" id="retry-recruiters">Try again</button></div>';
      document.getElementById("retry-recruiters").addEventListener("click", load);
    });
  }
  function formData(form) {
    return {
      recruiterName: form.elements.name.value.trim(),
      email: form.elements.email.value.trim(),
      companyName: form.elements.companyName.value.trim(),
      jobTitle: form.elements.jobTitle.value.trim(),
      jobDescription: form.elements.jobDescription.value.trim()
    };
  }
  document.getElementById("add-recruiter").addEventListener("click", function () {
    document.getElementById("rec-name").focus();
    document.getElementById("recruiter-form").scrollIntoView({behavior: "smooth", block: "center"});
  });
  document.getElementById("recruiter-form").addEventListener("submit", function (event) {
    event.preventDefault();
    var form = event.currentTarget;
    if (!form.reportValidity()) return;
    var button = form.querySelector('[type="submit"]');
    button.disabled = true;
    J.json("/api/recruiter", "POST", formData(form)).then(function () {
      form.reset();
      J.toast("Recruiter added.", "success");
      load();
    }).catch(function (error) { J.toast(error.message, "error"); })
      .finally(function () { button.disabled = false; });
  });
  document.getElementById("import-form").addEventListener("submit", function (event) {
    event.preventDefault();
    var form = event.currentTarget;
    if (!form.reportValidity()) return;
    var emails = document.getElementById("import-emails").value.split(/[\s,;]+/).map(function (email) { return email.trim(); }).filter(Boolean);
    var button = form.querySelector('[type="submit"]');
    button.disabled = true;
    J.json("/api/recruiter/import", "POST", {
      recruiters: emails.map(function (email) { return {email: email}; })
    }).then(function (result) {
      if (result && result.data && typeof result.data === "object") result = result.data;
      var added = J.value(result, ["added"], "—");
      var duplicate = J.value(result, ["duplicateEmails", "duplicates"], "—");
      var invalid = J.value(result, ["invalidEmails", "invalid"], "—");
      document.getElementById("import-result").innerHTML = '<p class="info-callout">Import result · Added: <b>' + J.escape(added) +
        '</b> · Duplicates: <b>' + J.escape(J.value(result, ["duplicates"], Array.isArray(duplicate) ? duplicate.length : "—")) +
        '</b> · Invalid: <b>' + J.escape(J.value(result, ["invalid"], Array.isArray(invalid) ? invalid.length : "—")) + '</b></p>';
      var hasSummary = J.value(result, ["added", "duplicates", "invalid"], null) !== null;
      J.toast(hasSummary ? "Recruiter import completed." : "Import request completed; result details were not included by the API.", hasSummary ? "success" : "");
      load();
    }).catch(function (error) { J.toast(error.message, "error"); })
      .finally(function () { button.disabled = false; });
  });
  document.getElementById("edit-recruiter-form").addEventListener("submit", function (event) {
    event.preventDefault();
    var form = event.currentTarget;
    if (!form.reportValidity()) return;
    var id = encodeURIComponent(form.elements.id.value);
    var button = form.querySelector('[type="submit"]');
    button.disabled = true;
    J.json("/api/recruiter/" + id, "PUT", formData(form)).then(function () {
      J.closeModal(editModal);
      J.toast("Recruiter updated.", "success");
      load();
    }).catch(function (error) { J.toast(error.message, "error"); })
      .finally(function () { button.disabled = false; });
  });
  list.addEventListener("click", function (event) {
    var edit = event.target.closest("[data-edit]");
    var remove = event.target.closest("[data-delete]");
    if (edit) {
      var id = edit.dataset.edit;
      edit.disabled = true;
      J.api("/api/recruiter/" + encodeURIComponent(id)).then(function (data) {
        var item = data && data.data && typeof data.data === "object" ? data.data : data;
        var form = document.getElementById("edit-recruiter-form");
        form.elements.id.value = id;
        [["name", "recruiterName"], ["email", "email"], ["companyName", "companyName"],
          ["jobTitle", "jobTitle"], ["jobDescription", "jobDescription"]].forEach(function (field) {
          form.elements[field[0]].value = J.value(item, [field[1]], "");
        });
        J.modal(editModal);
      }).catch(function (error) { J.toast(error.message, "error"); })
        .finally(function () { edit.disabled = false; });
    } else if (remove) {
      if (!window.confirm("Delete this recruiter? This action cannot be undone.")) return;
      remove.disabled = true;
      J.api("/api/recruiter/" + encodeURIComponent(remove.dataset.delete), {method: "DELETE"}).then(function (result) {
        J.toast(J.value(result, ["message"], "Recruiter deleted or deactivated."), "success");
        load();
      }).catch(function (error) { J.toast(error.message, "error"); remove.disabled = false; });
    }
  });
  document.getElementById("recruiter-search").addEventListener("input", render);
  document.getElementById("recruiter-filter").addEventListener("change", render);
  load();
})();
