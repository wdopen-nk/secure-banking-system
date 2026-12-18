import { getJson, postJson } from "./api.js";

const createButton = document.getElementById("create-account");
const statusMessage = document.getElementById("account-status");
const details = document.getElementById("account-details");
const accountSelect = document.getElementById("account-select");
const balance = document.getElementById("account-balance");
const movementForm = document.getElementById("movement");
const activityList = document.getElementById("recent-activity");
const noActivity = document.getElementById("no-activity");
const controls = [createButton, accountSelect, ...movementForm.querySelectorAll("input, button")];

async function runAccountAction(action) {
    statusMessage.textContent = "";
    controls.forEach(control => { control.disabled = true; });

    try {
        await action();
    } catch (error) {
        if (error.status === 401) {
            window.location.replace("/");
        } else {
            statusMessage.textContent = error.message;
        }
    } finally {
        controls.forEach(control => { control.disabled = false; });
    }
}

async function loadAccounts(preferredId) {
    const accounts = await getJson("/api/accounts");
    accountSelect.replaceChildren(...accounts.map(account => new Option(account.accountNumber, account.id)));
    details.hidden = accounts.length === 0;

    if (details.hidden) {
        statusMessage.textContent = "Create a demo account to get started.";
        return;
    }

    if (accounts.some(account => account.id === preferredId)) {
        accountSelect.value = preferredId;
    }

    await loadAccount();
}

async function loadAccount() {
    balance.textContent = "Loading…";
    activityList.replaceChildren();
    noActivity.hidden = true;

    const account = await getJson(`/api/accounts/${accountSelect.value}`);
    balance.textContent = `${account.currency} ${account.balance}`;
    noActivity.hidden = account.recentActivity.length > 0;

    for (const entry of account.recentActivity) {
        const item = document.createElement("li");
        const kind = entry.kind === "deposit" ? "Deposit" : "Withdrawal";
        const timestamp = new Date(entry.occurredAt).toLocaleString();
        item.textContent = `${kind} · ${account.currency} ${entry.amount} · ${timestamp}`;
        activityList.append(item);
    }
}

createButton.addEventListener("click", () => runAccountAction(async () => {
    const account = await postJson("/api/accounts");
    await loadAccounts(account.id);
    statusMessage.textContent = "Demo account created.";
}));

accountSelect.addEventListener("change", () => runAccountAction(loadAccount));

movementForm.addEventListener("submit", event => {
    event.preventDefault();
    const operation = event.submitter?.value;
    if (!operation) {
        return;
    }

    const fields = Object.fromEntries(new FormData(movementForm));
    const url = `/api/accounts/${accountSelect.value}/${operation}`;
    return runAccountAction(async () => {
        await postJson(url, fields);
        movementForm.reset();
        await loadAccount();
        statusMessage.textContent = operation === "deposits" ? "Deposit recorded." : "Withdrawal recorded.";
    });
});

await runAccountAction(loadAccounts);
