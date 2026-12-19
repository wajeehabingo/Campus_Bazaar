const apiConfiguredBaseUrl = String(window.CAMPUS_BAZAAR_API_URL || "").trim().replace(/\/$/, "");
const apiLocalBaseUrl = (window.location.hostname === "localhost" || window.location.hostname === "127.0.0.1")
  ? "http://localhost:5195"
  : window.location.origin;

const API_CONFIG = {
  MAIN_API_URL: apiConfiguredBaseUrl || apiLocalBaseUrl,
  STUDENT_PORT: "5500",
  ADMIN_PORT: "5501",
  TOKEN_KEY: "cb_token",
  USER_KEY: "cb_user",
  ADMIN_TOKEN_KEY: "cb_admin_token",
  ADMIN_USER_KEY: "cb_admin_user",
};

const DEPARTMENTS = [
  { code: "DS", name: "Data Science" },
  { code: "SE", name: "Software Engineering" },
  { code: "BDA", name: "Business Data Analytics" },
  { code: "APC", name: "Applied Computing" },
];

function isAdminPortal() {
  return window.location.port === API_CONFIG.ADMIN_PORT ||
    /^\/admin(?:-|\/|$)/i.test(window.location.pathname);
}

function enforcePortalPort(expectedPortal) {
  const currentPort = window.location.port;
  if (!currentPort) return;

  if (expectedPortal === "admin" && currentPort !== API_CONFIG.ADMIN_PORT) {
    window.location.href = `http://localhost:${API_CONFIG.ADMIN_PORT}${window.location.pathname}`;
  } else if (expectedPortal === "student" && currentPort !== API_CONFIG.STUDENT_PORT) {
    window.location.href = `http://localhost:${API_CONFIG.STUDENT_PORT}${window.location.pathname}`;
  }
}

function normalizeDeptCode(code) {
  if (!code) return "";
  const upper = String(code).trim().toUpperCase();
  return ["AC", "ACP", "APC"].includes(upper) ? "APC" : upper;
}

function getAuthToken() {
  const key = isAdminPortal() ? API_CONFIG.ADMIN_TOKEN_KEY : API_CONFIG.TOKEN_KEY;
  return localStorage.getItem(key);
}

function getAuthUser() {
  const key = isAdminPortal() ? API_CONFIG.ADMIN_USER_KEY : API_CONFIG.USER_KEY;
  const raw = localStorage.getItem(key);
  try {
    return raw ? JSON.parse(raw) : null;
  } catch {
    return null;
  }
}

function saveAuthSession(token, userObj = null) {
  const tokenKey = isAdminPortal() ? API_CONFIG.ADMIN_TOKEN_KEY : API_CONFIG.TOKEN_KEY;
  const userKey = isAdminPortal() ? API_CONFIG.ADMIN_USER_KEY : API_CONFIG.USER_KEY;

  if (token) localStorage.setItem(tokenKey, token);
  if (userObj) localStorage.setItem(userKey, JSON.stringify(userObj));
}

function clearAuthSession() {
  const tokenKey = isAdminPortal() ? API_CONFIG.ADMIN_TOKEN_KEY : API_CONFIG.TOKEN_KEY;
  const userKey = isAdminPortal() ? API_CONFIG.ADMIN_USER_KEY : API_CONFIG.USER_KEY;

  localStorage.removeItem(tokenKey);
  localStorage.removeItem(userKey);
}

function getAuthHeaders(extraHeaders = {}) {
  const token = getAuthToken();
  return {
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...extraHeaders,
  };
}

async function callMainApi(endpoint, options = {}) {
  const isFormData = options.body instanceof FormData;
  const headers = getAuthHeaders(
    isFormData ? options.headers || {} : { "Content-Type": "application/json", ...(options.headers || {}) }
  );
  const controller = new AbortController();
  const abortFromCaller = () => controller.abort();
  if (options.signal) {
    if (options.signal.aborted) controller.abort();
    else options.signal.addEventListener("abort", abortFromCaller, { once: true });
  }
  const timeoutId = window.setTimeout(() => controller.abort(), 15000);

  try {
    const response = await fetch(`${API_CONFIG.MAIN_API_URL}${endpoint}`, {
      ...options,
      headers,
      signal: controller.signal,
    });
    const contentType = response.headers.get("content-type") || "";
    const payload = contentType.includes("application/json")
      ? await response.json()
      : await response.text();
    return { ok: response.ok, status: response.status, payload };
  } finally {
    window.clearTimeout(timeoutId);
    options.signal?.removeEventListener("abort", abortFromCaller);
  }
}
