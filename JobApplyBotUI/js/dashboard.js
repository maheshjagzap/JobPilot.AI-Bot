(function () {
  "use strict";
  var J = window.JobApply;
  var aliases = {
    resumes: [["totalResumes", "totalResumeCount", "resumeCount", "resumes"], "Total resumes", "▤"],
    recruiters: [["totalRecruiters", "totalRecruiterCount", "recruiterCount", "recruiters"], "Total recruiters", "♙"],
    emailsSent: [["emailsSent", "totalEmailsSent", "sentCount"], "Emails sent", "✉"],
    pending: [["pendingApplications", "pendingApplicationCount", "pendingCount"], "Pending applications", "◷"],
    failed: [["failedApplications", "failedApplicationCount", "failedCount"], "Failed applications", "!" ]
  };
  function displayValue(value) {
    return value === undefined || value === null || typeof value === "object" ? "—" : J.escape(value);
  }
  function renderStats(data) {
    var host = document.getElementById("dashboard-stats");
    host.innerHTML = Object.keys(aliases).map(function (key) {
      var info = aliases[key];
      var value = J.value(data, info[0], null);
      return '<article class="card stat-card"><div class="stat-top"><span>' + info[1] + '</span><span class="stat-icon">' + info[2] +
        '</span></div><div class="stat-value">' + displayValue(value) + '</div><div class="stat-caption">' +
        (value === null ? "Not provided by the API" : "From your workspace") + '</div></article>';
    }).join("");
  }
  function dateText(value) {
    if (!value) return "—";
    var date = new Date(value);
    return isNaN(date.getTime()) ? J.escape(value) : date.toLocaleDateString(undefined, {month: "short", day: "numeric"});
  }
  function renderApplications(payload) {
    var body = document.getElementById("recent-applications");
    var apps = J.list(payload).slice(0, 5);
    if (!apps.length) {
      body.innerHTML = '<tr><td colspan="4"><div class="empty-state"><h3>No recent applications</h3><p>When the API returns application history, your latest activity will show here.</p></div></td></tr>';
      document.getElementById("recent-activity").innerHTML = '<div class="empty-state"><div class="empty-icon">◷</div><h3>No recent application activity</h3><p>Application updates will appear here when available.</p></div>';
      return;
    }
    body.innerHTML = apps.map(function (item) {
      var status = String(J.value(item, ["status", "applicationStatus"], "Pending")).toLowerCase();
      var company = J.value(item, ["companyName", "company"], "");
      var email = J.value(item, ["recruiterEmail", "email"], "—");
      var subject = J.value(item, ["subject"], "Application");
      return '<tr><td>' + J.escape(company ? company + " · " + subject : subject) + '</td><td>' + J.escape(email) +
        '</td><td><span class="status status-' + J.escape(status) + '">' + J.escape(status) + '</span></td><td>' +
        dateText(J.value(item, ["sentAt", "sentDate", "createdAt", "applicationDate"], "")) + '</td></tr>';
    }).join("");
    document.getElementById("recent-activity").innerHTML = apps.slice(0, 4).map(function (item) {
      var status = String(J.value(item, ["status", "applicationStatus"], "Pending"));
      var company = J.value(item, ["companyName"], J.value(item, ["recruiterEmail"], "Recruiter"));
      return '<div class="activity-item"><span class="activity-dot"></span><span><b>' +
        J.escape(status + " application · " + company) + '</b><small>' +
        dateText(J.value(item, ["sentAt", "createdAt"], "")) + '</small></span></div>';
    }).join("");
  }
  function renderResume(payload) {
    var host = document.getElementById("default-resume");
    var resumes = J.list(payload);
    var selected = resumes.filter(function (resume) {
      return J.value(resume, ["isDefault", "default"], false) === true;
    })[0];
    if (!selected) {
      host.innerHTML = '<div class="empty-state"><div class="empty-icon">▤</div><h3>No default resume selected</h3><p>Choose a default resume from My Resumes.</p><a class="button button-secondary button-small" href="resumes.html">Manage resumes</a></div>';
      return;
    }
    host.innerHTML = '<div class="default-resume"><span class="resume-symbol">PDF</span><span class="list-row-main"><b>' +
      J.escape(J.value(selected, ["fileName", "name", "originalFileName"], "Resume")) +
      '</b><small>Default resume</small></span><span class="badge">DEFAULT</span></div>';
  }
  J.api("/api/dashboard/stats").then(function (data) {
    var stats = data && data.data && typeof data.data === "object" ? data.data : data;
    renderStats(stats || {});
  }).catch(function (error) {
    document.getElementById("dashboard-stats").innerHTML = '<div class="card empty-state"><h3>Dashboard stats unavailable</h3><p>' + J.escape(error.message) + '</p></div>';
  });
  J.api("/api/dashboard/recent-applications?count=5").then(function (payload) {
    var items = J.list(payload);
    renderApplications(items);
  }).catch(function (error) {
    document.getElementById("recent-applications").innerHTML = '<tr><td colspan="4" class="muted">' + J.escape(error.message) + '</td></tr>';
    document.getElementById("recent-activity").innerHTML = '<div class="empty-state"><h3>Recent activity unavailable</h3><p>' + J.escape(error.message) + '</p></div>';
  });
  J.api("/api/resume").then(renderResume).catch(function (error) {
    document.getElementById("default-resume").innerHTML = '<div class="empty-state"><h3>Resume information unavailable</h3><p>' + J.escape(error.message) + '</p></div>';
  });
})();
