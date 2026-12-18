import { getJson, postJson } from "./api.js";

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
            await postJson(form.action, fields);
            onSuccess(form, message, fields.email);
        }

        catch (error) {
            message.textContent = error.message;
        }

        finally {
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
    try {
        const { email } = await getJson("/api/auth/session");
        sessionMessage.textContent = `Signed in as ${email}`;
    } 
    
    catch (error) {
        if (error.status === 401) {
            window.location.replace("/");
        }

        else {
            sessionMessage.textContent = "Could not load your session. Refresh to try again.";
        }
    }
}
