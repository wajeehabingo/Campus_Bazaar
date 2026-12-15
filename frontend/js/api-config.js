const API_CONFIG = {
  ML_API_URL: "http://127.0.0.1:8000",
  MAIN_API_URL: "http://localhost:5000", // Update port later if your C# teammate uses another localhost port
  TOKEN_KEY: "cb_token",
  USER_KEY: "cb_user",
};

const DEPARTMENTS = [
  { code: "DS", name: "Data Science" },
  { code: "SE", name: "Software Engineering" },
  { code: "BDA", name: "Business Data Analytics" },
  { code: "APC", name: "Applied Computing" },
];

function normalizeDeptCode(code) {
  if (!code) return "";
  const upper = String(code).trim().toUpperCase();
  return upper === "APC" ? "APC" : upper;
}

function getAuthToken() {
  return localStorage.getItem(API_CONFIG.TOKEN_KEY);
}

function saveAuthSession(token, userObj = null) {
  if (token) localStorage.setItem(API_CONFIG.TOKEN_KEY, token);
  if (userObj) localStorage.setItem(API_CONFIG.USER_KEY, JSON.stringify(userObj));
}

function clearAuthSession() {
  localStorage.removeItem(API_CONFIG.TOKEN_KEY);
  localStorage.removeItem(API_CONFIG.USER_KEY);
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

  const response = await fetch(`${API_CONFIG.MAIN_API_URL}${endpoint}`, {
    ...options,
    headers,
  });

  const payload = await response.json().catch(() => null);
  return { ok: response.ok, status: response.status, payload };
}