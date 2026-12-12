async function submitForm(url, fields) {
    const tokenResponse = await fetch("/api/auth/csrf", { cache: "no-store" });

    if (!tokenResponse.ok) {
        throw new Error("Could not start a form session. Please try again.");
    }

    const { requestToken } = await tokenResponse.json();
    const response = await fetch(url, {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
            "X-CSRF-TOKEN": requestToken
        },
        body: JSON.stringify(fields)
    });

    if (!response.ok) {
        const problem = await response.json().catch(() => null);
        throw new Error(problem?.title ?? "The request failed. Please try again.");
    }
}

function bindForm(id, onSuccess) {
    const form = document.getElementById(id);
    if (!form) {
        return;
    }

    const message = form.querySelector(".form-message");
    const button = form.querySelector("button");

    form.addEventListener("submit", async event => {
        event.preventDefault();
        const fields = Object.fromEntries(new FormData(form));
        message.textContent = "";
        button.disabled = true;

        try {
            await submitForm(form.action, fields);
            onSuccess(form, message, fields.email);
        } catch (error) {
            message.textContent = error.message;
        } finally {
            button.disabled = false;
        }
    });
}

bindForm("register", (form, message, email) => {
    form.reset();
    message.textContent = "Account created. You can now sign in.";
    document.getElementById("sign-in-email").value = email;
    document.getElementById("sign-in-password").focus();
});

bindForm("sign-in", () => window.location.assign("/account"));
bindForm("sign-out", () => window.location.assign("/"));

const sessionMessage = document.getElementById("session-message");

if (sessionMessage) {
    const loadError = "Could not load your session. Refresh to try again.";

    try {
        const response = await fetch("/api/auth/session", { cache: "no-store" });
        if (response.status === 401) {
            window.location.replace("/");
        } else if (response.ok) {
            const { email } = await response.json();
            sessionMessage.textContent = `Signed in as ${email}`;
        } else {
            sessionMessage.textContent = loadError;
        }
    } catch {
        sessionMessage.textContent = loadError;
    }
}
