const API_BASE = (typeof APP_CONFIG !== "undefined" && APP_CONFIG.API_BASE_URL)
    ? APP_CONFIG.API_BASE_URL
    : "http://localhost:5195";

const TOKEN_STORAGE_KEY = "campusbazaar_token";

const ENDPOINTS = {
    login: "/api/auth/login",
    register: "/api/auth/register",
    profile: "/api/auth/me",
    resources: "/api/resources",
    upload: "/api/resources/upload",
    conversations: "/api/chat/conversations",
    messages: "/api/chat/messages",
    adminUsers: "/api/admin/users",
    adminReports: "/api/admin/reports"
};

function getAuthToken() {
    return sessionStorage.getItem(TOKEN_STORAGE_KEY) || sessionStorage.getItem("learnhub_token");
}

async function apiRequest(path, options = {}) {
    const headers = new Headers(options.headers || {});

    if (options.body && !(options.body instanceof FormData)) {
        headers.set("Content-Type", "application/json");
    }

    const token = getAuthToken();
    if (token) {
        headers.set("Authorization", `Bearer ${token}`);
    }

    let response;
    try {
        response = await fetch(`${API_BASE}${path}`, {
            ...options,
            headers
        });
    } catch {
        throw new Error("Cannot connect to the backend server.");
    }

    const contentType = response.headers.get("content-type") || "";
    const data = contentType.includes("application/json")
        ? await response.json()
        : await response.text();

    if (!response.ok) {
        throw new Error(
            data?.message ||
            data?.error ||
            `Request failed: ${response.status}`
        );
    }

    return data;
}

const API = {
    login(data) {
        return apiRequest(ENDPOINTS.login, {
            method: "POST",
            body: JSON.stringify(data)
        });
    },

    register(data) {
        return apiRequest(ENDPOINTS.register, {
            method: "POST",
            body: JSON.stringify(data)
        });
    },

    profile() {
        return apiRequest(ENDPOINTS.profile);
    },

    resources(params = "") {
        return apiRequest(`${ENDPOINTS.resources}${params}`);
    },

    upload(formData) {
        return apiRequest(ENDPOINTS.upload, {
            method: "POST",
            body: formData
        });
    },

    sendMessage(payload) {
        return apiRequest(ENDPOINTS.messages, {
            method: "POST",
            body: JSON.stringify(payload)
        });
    },

    conversations() {
        return apiRequest(ENDPOINTS.conversations);
    },

    adminUsers() {
        return apiRequest(ENDPOINTS.adminUsers);
    },

    deleteResource(id) {
        return apiRequest(`${ENDPOINTS.resources}/${encodeURIComponent(id)}`, {
            method: "DELETE"
        });
    },

    async download(id) {
        const token = getAuthToken();
        const response = await fetch(
            `${API_BASE}/api/resources/${encodeURIComponent(id)}/download`,
            {
                headers: token ? { Authorization: `Bearer ${token}` } : {}
            }
        );

        if (!response.ok) {
            throw new Error("Download failed.");
        }

        const blob = await response.blob();
        const url = URL.createObjectURL(blob);
        const link = document.createElement("a");

        link.href = url;
        link.download = `resource-${id}`;
        link.click();

        URL.revokeObjectURL(url);
    }
};
