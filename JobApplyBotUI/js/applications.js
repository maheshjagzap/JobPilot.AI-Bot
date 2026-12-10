(function () {
  "use strict";
  var J = window.JobApply;
  function idOf(item) { return J.value(item, ["id", "applicationId"], null); }
  function loadHistory() {
    var host = document.getElementById("application-history");
    host.innerHTML = '<tr><td colspan="7" class="loading">Loading application history…</td></tr>';
    J.api("/api/application").then(function (data) {
      var items = J.list(data);
      if (!items.length) {
        host.innerHTML = '<tr><td colspan="7"><div class="empty-state"><h3>No applications yet</h3><p>Applications sent from Quick Email will appear here.</p><a class="button button-secondary button-small" href="quick-email.html">Go to Quick Email</a></div></td></tr>';
        return;
      }
      host.innerHTML = items.map(function (item) {
        var id = idOf(item);
        var status = String(J.value(item, ["status", "applicationStatus"], "Pending")).toLowerCase();
        var sent = J.value(item, ["sentDate", "sentAt", "createdAt"], null);
        var date = sent && !isNaN(new Date(sent).getTime()) ? new Date(sent).toLocaleDateString() : "—";
        return '<tr><td>' + J.escape(J.value(item, ["recruiterEmail", "email"], "—")) + '</td><td>' +
          J.escape(J.value(item, ["companyName", "company"], "—")) + '</td><td>' +
          J.escape(J.value(item, ["subject", "emailSubject"], "—")) + '</td><td>' +
          J.escape(J.value(item, ["resumeFileName", "resumeName"], "—")) + '</td><td><span class="status status-' +
          J.escape(status) + '">' + J.escape(status) + '</span></td><td>' + J.escape(date) + '</td><td>' +
          (id !== null ? '<button class="button button-secondary button-small" data-application-detail="' + J.escape(id) + '">View</button>' : "—") + '</td></tr>';
      }).join("");
    }).catch(function (error) {
      host.innerHTML = '<tr><td colspan="7" class="muted">' + J.escape(error.message) + '</td></tr>';
    });
  }
  document.getElementById("stop-sending").addEventListener("click", function (event) {
    var button = event.currentTarget;
    button.disabled = true;
    J.api("/api/application/stop", {method: "POST"}).then(function (data) {
      J.toast(data && typeof data === "object"
        ? String(J.value(data, ["message"], "Stop request sent to backend."))
        : "Stop request sent to backend.", "success");
      loadHistory();
    }).catch(function (error) { J.toast(error.message, "error"); })
      .finally(function () { button.disabled = false; });
  });
  document.getElementById("application-history").addEventListener("click", function (event) {
    var button = event.target.closest("[data-application-detail]");
    if (!button) return;
    button.disabled = true;
    J.api("/api/application/" + encodeURIComponent(button.dataset.applicationDetail)).then(function (data) {
      var detail = data && data.data && typeof data.data === "object" ? data.data : data;
      var entries = [
        ["Recruiter", J.value(detail, ["recruiterEmail", "email"], "—")],
        ["Company", J.value(detail, ["companyName", "company"], "—")],
        ["Subject", J.value(detail, ["subject", "emailSubject"], "—")],
        ["Status", J.value(detail, ["status", "applicationStatus"], "—")],
        ["Resume", J.value(detail, ["resumeFileName", "resumeName"], "—")],
        ["Sent at", J.value(detail, ["sentAt", "sentDate"], "Not sent yet")]
      ];
      document.getElementById("application-detail-content").innerHTML = entries.map(function (entry) {
        return '<p><b>' + entry[0] + '</b><br>' + J.escape(entry[1]) + '</p>';
      }).join("") + '<h3>Message</h3><div class="template-preview">' +
        J.escape(J.value(detail, ["body", "message", "emailBody", "messageBody"], "Message not provided by API.")) + '</div>';
      J.modal(document.getElementById("application-detail-modal"));
    }).catch(function (error) { J.toast(error.message, "error"); })
      .finally(function () { button.disabled = false; });
  });
  document.getElementById("refresh-applications").addEventListener("click", loadHistory);
  loadHistory();
  window.setInterval(loadHistory, 10000);
})();
