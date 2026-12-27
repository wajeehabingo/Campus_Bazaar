// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

document.addEventListener("DOMContentLoaded", () => {
    const form = document.getElementById("resourceSearchForm");
    const input = document.getElementById("resourceSearchInput");
    const clearBtn = document.getElementById("clearSearchBtn");
    const statusEl = document.getElementById("searchStatus");
    const resultsEl = document.getElementById("searchResults");

    if (!form || !input || !clearBtn || !statusEl || !resultsEl) {
        return;
    }

    let debounceTimer = null;

    function escapeHtml(value) {
        const div = document.createElement("div");
        div.textContent = value == null ? "" : String(value);
        return div.innerHTML;
    }

    function formatDate(dateString) {
        if (!dateString) {
            return "";
        }
        const parsed = new Date(dateString);
        return Number.isNaN(parsed.getTime()) ? String(dateString) : parsed.toLocaleDateString();
    }

    function renderResults(items, message) {
        if (!Array.isArray(items) || items.length === 0) {
            resultsEl.innerHTML = "";
            statusEl.textContent = message || "No matching resources found.";
            return;
        }

        statusEl.textContent = message || `Found ${items.length} resource(s).`;

        resultsEl.innerHTML = items.map((item) => {
            const title = escapeHtml(item.title ?? "Untitled Resource");
            const course = escapeHtml(item.course ?? "General");
            const fileType = escapeHtml(item.fileType ?? "File");
            const uploadDate = escapeHtml(formatDate(item.uploadDate));
            const resourceId = escapeHtml(item.resourceId ?? "");

            return `
                <div class="col-12 col-md-8 col-lg-7">
                    <div class="card shadow-sm border-0">
                        <div class="card-body">
                            <div class="d-flex justify-content-between align-items-start gap-2">
                                <h5 class="card-title mb-1">${title}</h5>
                                <span class="badge bg-secondary">${fileType}</span>
                            </div>
                            <p class="card-text text-muted mb-2">${course}</p>
                            <div class="small text-muted d-flex justify-content-between">
                                <span>ID: ${resourceId}</span>
                                <span>${uploadDate}</span>
                            </div>
                        </div>
                    </div>
                </div>
            `;
        }).join("");
    }

    async function performSearch(query) {
        const trimmed = query.trim();

        if (!trimmed) {
            resultsEl.innerHTML = "";
            statusEl.textContent = "Type a keyword and press Search to find resources.";
            return;
        }

        statusEl.textContent = `Searching for "${trimmed}"...`;

        try {
            const url = `/api/resources/search?q=${encodeURIComponent(trimmed)}`;
            const response = await fetch(url, {
                headers: { "Accept": "application/json" }
            });

            const payload = await response.json();

            if (!response.ok || payload.success === false) {
                const errorText = Array.isArray(payload.errors) && payload.errors.length > 0
                    ? payload.errors.join(", ")
                    : (payload.message || "Unable to search resources right now.");
                resultsEl.innerHTML = "";
                statusEl.textContent = errorText;
                return;
            }

            renderResults(payload.data, payload.message);
        } catch (err) {
            resultsEl.innerHTML = "";
            statusEl.textContent = "Network error while searching resources.";
            console.error("Search request failed:", err);
        }
    }

    form.addEventListener("submit", (event) => {
        event.preventDefault();
        clearTimeout(debounceTimer);
        performSearch(input.value);
    });

    input.addEventListener("input", () => {
        clearTimeout(debounceTimer);
        debounceTimer = setTimeout(() => {
            performSearch(input.value);
        }, 250);
    });

    clearBtn.addEventListener("click", () => {
        clearTimeout(debounceTimer);
        input.value = "";
        resultsEl.innerHTML = "";
        statusEl.textContent = "";
        input.focus();
    });
});