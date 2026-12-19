const appConfiguredBaseUrl = String(window.CAMPUS_BAZAAR_API_URL || "").trim().replace(/\/$/, "");
const appLocalBaseUrl = (window.location.hostname === "localhost" || window.location.hostname === "127.0.0.1")
    ? "http://localhost:5195"
    : window.location.origin;

const APP_CONFIG = {
    API_BASE_URL: appConfiguredBaseUrl || appLocalBaseUrl,
    ENDPOINTS: {
        RESOURCES: "/api/resources",
        AUTH_LOGIN: "/api/auth/login",
        AUTH_REGISTER: "/api/auth/register",
        UPLOAD: "/api/resources/upload"
    }
};

const API = {
    async request(endpoint, options = {}) {
        const token = localStorage.getItem("cb_token");
        const headers = options.headers || {};

        if (token) {
            headers["Authorization"] = `Bearer ${token}`;
        }

        const response = await fetch(`${APP_CONFIG.API_BASE_URL}${endpoint}`, {
            ...options,
            headers
        });

        if (!response.ok) {
            throw new Error(`Server error (${response.status})`);
        }

        return await response.json();
    },

    resources() {
        return this.request("/api/resources");
    },

    login(credentials) {
        return this.request("/api/auth/login", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(credentials)
        });
    },

    register(userData) {
        return this.request("/api/auth/register", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(userData)
        });
    },

    upload(formData) {
        return this.request("/api/resources/upload", {
            method: "POST",
            body: formData
        });
    },

    chat(message, history) {
        return this.request("/api/ai/ask", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ question: message })
        });
    },

    async download(id) {
        window.open(`${APP_CONFIG.API_BASE_URL}/api/resources/${id}/download`, "_blank");
    }
};
