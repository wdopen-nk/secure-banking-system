async function requestJson(url, options) {
    const response = await fetch(url, options);
    if (!response.ok) {
        const problem = await response.json().catch(() => null);
        const error = new Error(problem?.title ?? "The request failed. Please try again.");
        error.status = response.status;
        throw error;
    }

    return response.status === 204 ? undefined : response.json();
}

export function getJson(url) {
    return requestJson(url, { cache: "no-store" });
}

export async function postJson(url, fields = {}) {
    const { requestToken } = await getJson("/api/auth/csrf");
    return requestJson(url, {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
            "X-CSRF-TOKEN": requestToken
        },
        body: JSON.stringify(fields)
    });
}
