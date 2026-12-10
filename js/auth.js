(function () {
  "use strict";
  if (window.location.search) {
    window.history.replaceState(null, "", window.location.pathname + window.location.hash);
  }
  var form = document.getElementById("login-form");
  if (!form) return;
  var isRegistering = false;
  document.querySelectorAll("[data-password-toggle]").forEach(function (button) {
    button.addEventListener("click", function () {
      var input = document.getElementById("password");
      var show = input.type === "password";
      input.type = show ? "text" : "password";
      button.textContent = show ? "Hide" : "Show";
      button.setAttribute("aria-label", show ? "Hide password" : "Show password");
    });
  });
  document.getElementById("auth-mode-toggle").addEventListener("click", function () {
    isRegistering = !isRegistering;
    var fullNameField = document.getElementById("full-name-field");
    fullNameField.hidden = !isRegistering;
    form.elements.fullName.required = isRegistering;
    form.elements.password.minLength = isRegistering ? 8 : 0;
    document.querySelector(".login-form h2").textContent = isRegistering ? "Create your account" : "Sign in to your account";
    document.querySelector(".login-form > .muted").textContent = isRegistering
      ? "Create your personal workspace to get started."
      : "Enter your details to access your workspace.";
    document.querySelector(".login-submit").innerHTML = isRegistering
      ? 'Create account <span aria-hidden="true">→</span>'
      : 'Sign in <span aria-hidden="true">→</span>';
    document.getElementById("auth-mode-prompt").firstChild.textContent = isRegistering
      ? "Already have an account? "
      : "New here? ";
    this.textContent = isRegistering ? "Sign in" : "Create an account";
    document.getElementById("login-message").textContent = "";
  });
  form.addEventListener("submit", function (event) {
    event.preventDefault();
    var button = form.querySelector('[type="submit"]');
    var message = document.getElementById("login-message");
    var email = form.elements.email.value.trim();
    var password = form.elements.password.value;
    if (!form.reportValidity()) return;
    message.textContent = "";
    button.disabled = true;
    button.textContent = "Signing in…";
    var authPath = isRegistering ? "/api/auth/register" : "/api/auth/login";
    var authPayload = isRegistering
      ? {fullName: form.elements.fullName.value.trim(), email: email, password: password}
      : {email: email, password: password};
    window.JobApply.json(authPath, "POST", authPayload)
      .then(function (response) {
        var result = response && response.data && typeof response.data === "object" ? response.data : response;
        var token = typeof result === "string" ? result : window.JobApply.value(result, ["token", "accessToken", "access_token"], null);
        if (!token || typeof token !== "string") {
          throw new Error("The login response did not contain an authentication token. Confirm your API response contract.");
        }
        window.JobApply.setToken(token);
        window.JobApply.setUser({
          fullName: window.JobApply.value(result, ["fullName", "name"], ""),
          email: window.JobApply.value(result, ["email"], email)
        });
        window.location.href = "dashboard.html";
      })
      .catch(function (error) {
        message.textContent = error.message;
        window.JobApply.toast(error.message, "error");
      })
      .finally(function () {
        button.disabled = false;
        button.innerHTML = isRegistering
          ? 'Create account <span aria-hidden="true">→</span>'
          : 'Sign in <span aria-hidden="true">→</span>';
      });
  });
})();
