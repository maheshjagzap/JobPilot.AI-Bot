(function () {
  "use strict";
  var J = window.JobApply;
  var select = document.getElementById("analysis-resume");
  var results = document.getElementById("analysis-results");
  var analyzeButton = document.getElementById("analyze-resume");
  var requestedId = new URLSearchParams(window.location.search).get("id");
  var resumes = [];
  function idOf(item) { return J.value(item, ["id", "resumeId"], null); }
  function renderList(title, values) {
    if (!Array.isArray(values)) {
      if (values === null || values === undefined || values === "") return '<div class="info-callout">No ' + title.toLowerCase() + ' information was extracted.</div>';
      values = [values];
    }
    if (!values.length) return '<div class="info-callout">No ' + title.toLowerCase() + ' information was extracted.</div>';
    var entries = values.map(function (item) {
      if (item && typeof item === "object") {
        return Object.keys(item).map(function (key) {
          var value = item[key];
          return value !== null && value !== undefined ? '<b>' + J.escape(key) + ':</b> ' + J.escape(value) : "";
        }).filter(Boolean).join(" · ");
      }
      return J.escape(item);
    }).filter(Boolean);
    return '<ul style="margin:0;padding-left:18px">' + entries.map(function (entry) {
      return '<li style="margin:5px 0">' + entry + '</li>';
    }).join("") + '</ul>';
  }
  function render(data) {
    var payload = data && data.data && typeof data.data === "object" ? data.data : data;
    if (!payload || typeof payload !== "object") {
      results.innerHTML = '<section class="card"><div class="empty-state"><h3>No analysis data returned</h3><p>The API response did not include analysis information.</p></div></section>';
      return;
    }
    var score = J.value(payload, ["heuristicScore", "score", "resumeScore", "qualityScore"], null);
    var skills = J.value(payload, ["technicalSkills", "skills"], []);
    var years = J.value(payload, ["experienceYears"], null);
    var experience = J.value(payload, ["experience", "workExperience"], years === null ? [] : [String(years) + " years"]);
    var educationFlag = J.value(payload, ["hasEducationSection"], null);
    var projectsFlag = J.value(payload, ["hasProjectsSection"], null);
    var education = educationFlag === null ? [] : [educationFlag ? "Education section detected; detailed education entries are not returned by the backend." : "Education section not detected."];
    var projects = projectsFlag === null ? [] : [projectsFlag ? "Projects section detected; project details are not returned by the backend." : "Projects section not detected."];
    var missing = J.value(payload, ["missingSections"], []);
    var warnings = J.value(payload, ["warnings"], []);
    var checks = [
      ["Contact information", J.value(payload, ["hasContactInfo"], null)],
      ["Skills section", J.value(payload, ["hasSkillsSection"], null)],
      ["Experience section", J.value(payload, ["hasExperienceSection"], null)],
      ["Education section", J.value(payload, ["hasEducationSection"], null)],
      ["Projects section", J.value(payload, ["hasProjectsSection"], null)]
    ].filter(function (check) { return check[1] !== null; }).map(function (check) {
      return check[0] + ": " + (check[1] ? "detected" : "not detected");
    });
    var personal = J.value(payload, ["extractedInformation", "extractedInfo", "personalInformation"], null);
    if (!personal) {
      personal = {
        "Candidate name": J.value(payload, ["candidateName"], null),
        "Email": J.value(payload, ["email"], null),
        "Phone": J.value(payload, ["phone"], null),
        "Experience (years)": years,
        "Summary": J.value(payload, ["summary"], null),
        "Resume text length": J.value(payload, ["textLength"], null),
        "Analysis date": J.value(payload, ["analysisDate"], null)
      };
      Object.keys(personal).forEach(function (key) {
        if (personal[key] === null || personal[key] === "") delete personal[key];
      });
    }
    var scoreMarkup = score === null ? "" : '<section class="card analysis-score"><div class="score-ring">' +
      J.escape(score) + '</div><div><h2 class="card-title">Internal resume score</h2><p class="card-subtitle">A basic resume quality indicator from your backend; not a guaranteed ATS score.</p></div></section>';
    var personalMarkup = "";
    if (personal && typeof personal === "object" && !Array.isArray(personal)) {
      personalMarkup = '<section class="card"><div class="card-header"><h2>Extracted information</h2></div><div class="card-body"><div class="field-grid">' +
        Object.keys(personal).map(function (key) {
          var value = personal[key];
          return '<div><span class="eyebrow">' + J.escape(key) + '</span><div>' +
            J.escape(typeof value === "object" ? JSON.stringify(value) : value) + '</div></div>';
        }).join("") + '</div></div></section>';
    } else {
      personalMarkup = '<section class="card"><div class="card-header"><h2>Extracted information</h2></div><div class="card-body"><div class="info-callout">The backend did not provide extracted personal information.</div></div></section>';
    }
    var sections = [
      ["Technical skills", skills], ["Experience", experience], ["Education", education], ["Projects", projects],
      ["Missing resume sections", missing], ["Quality checks", checks], ["Warnings", warnings]
    ];
    results.innerHTML = '<div class="stack">' + scoreMarkup + personalMarkup + sections.map(function (section) {
      return '<section class="card"><div class="card-header"><h2>' + section[0] + '</h2></div><div class="card-body">' +
        renderList(section[0], section[1]) + '</div></section>';
    }).join("") + '</div>';
  }
  function setSelect() {
    if (!resumes.length) {
      select.innerHTML = '<option value="">No resumes available</option>';
      analyzeButton.disabled = true;
      return;
    }
    select.innerHTML = '<option value="">Choose a resume</option>' + resumes.map(function (item) {
      var id = idOf(item);
      return '<option value="' + J.escape(id == null ? "" : id) + '">' +
        J.escape(J.value(item, ["fileName", "originalFileName", "name"], "Resume")) + '</option>';
    }).join("");
    if (requestedId) select.value = requestedId;
    analyzeButton.disabled = !select.value;
    if (select.value) loadExisting();
  }
  function loadExisting() {
    if (!select.value) return;
    results.innerHTML = '<section class="card"><div class="loading">Loading saved analysis…</div></section>';
    J.api("/api/resume/" + encodeURIComponent(select.value) + "/analysis").then(render).catch(function () {
      results.innerHTML = '<section class="card"><div class="empty-state"><div class="empty-icon">⌕</div><h3>No saved analysis available</h3><p>Choose Analyze Resume to request fresh analysis from your backend.</p></div></section>';
    });
  }
  select.addEventListener("change", function () {
    analyzeButton.disabled = !select.value;
    results.innerHTML = '<section class="card"><div class="empty-state"><h3>Ready to analyze</h3><p>Choose Analyze Resume to request updated results.</p></div></section>';
  });
  analyzeButton.addEventListener("click", function () {
    if (!select.value) {
      J.toast("Choose a resume first.", "error");
      return;
    }
    analyzeButton.disabled = true;
    analyzeButton.textContent = "Analyzing…";
    results.innerHTML = '<section class="card"><div class="loading">Analyzing resume…</div></section>';
    var path = "/api/resume/" + encodeURIComponent(select.value);
    J.api(path + "/analyze", {method: "POST"}).then(function (response) {
      var payload = response && response.data ? response.data : response;
      if (payload && typeof payload === "object" &&
        (J.value(payload, ["heuristicScore", "score", "resumeScore", "qualityScore", "technicalSkills", "skills", "candidateName", "missingSections", "extractedInformation"], null) !== null)) {
        render(payload);
        return null;
      }
      return J.api(path + "/analysis").then(render);
    }).catch(function (error) {
      results.innerHTML = '<section class="card"><div class="empty-state"><h3>Analysis could not be completed</h3><p>' + J.escape(error.message) + '</p><p>Please confirm the resume can be read and try again.</p></div></section>';
      J.toast(error.message, "error");
    }).finally(function () {
      analyzeButton.disabled = !select.value;
      analyzeButton.textContent = "Analyze resume";
    });
  });
  J.api("/api/resume").then(function (data) {
    resumes = J.list(data);
    setSelect();
  }).catch(function (error) {
    select.innerHTML = '<option value="">Could not load resumes</option>';
    analyzeButton.disabled = true;
    results.innerHTML = '<section class="card"><div class="empty-state"><h3>Could not load resumes</h3><p>' + J.escape(error.message) + '</p></div></section>';
  });
})();
