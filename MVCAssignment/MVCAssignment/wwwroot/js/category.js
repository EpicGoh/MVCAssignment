"use strict";

const searchBox = document.getElementById("searchBox");
const sortSelect = document.getElementById("sortSelect");
const pageSizeSelect = document.getElementById("pageSizeSelect");
const categoryRows = document.getElementById("categoryRows");
const previousPage = document.getElementById("previousPage");
const nextPage = document.getElementById("nextPage");
const pageInfo = document.getElementById("pageInfo");
const sortableHeaders = document.querySelectorAll(".sortable-th");

let currentPage = 1;
let totalPages = 1;
let debounceTimer = null;
let currentSort = sortSelect?.value || "name";

function antiForgeryInput() {
    const token = document.querySelector(
        "#antiForgeryForm input[name='__RequestVerificationToken']"
    );

    return token
        ? `<input type="hidden" name="__RequestVerificationToken" value="${escapeHtml(token.value)}">`
        : "";
}

function escapeHtml(value) {
    const element = document.createElement("div");
    element.textContent = value ?? "";
    return element.innerHTML;
}

function showActionMessage(message, isError = false) {
    let status = document.getElementById("categoryActionMessage");

    if (!status) {
        status = document.createElement("div");
        status.id = "categoryActionMessage";
        status.setAttribute("role", "status");

        const table = categoryRows?.closest("table");
        if (table) {
            table.insertAdjacentElement("beforebegin", status);
        }
    }

    status.className = `alert ${isError ? "alert-danger" : "alert-success"}`;
    status.textContent = message;
}

function updateSortIndicators() {
    const activeColumn = currentSort.replace(/_desc$/, "");
    const descending = currentSort.endsWith("_desc");

    sortableHeaders.forEach(header => {
        const label = header.dataset.label;
        const isActive = header.dataset.sort === activeColumn;

        header.textContent = isActive
            ? `${label} ${descending ? "↓" : "↑"}`
            : label;

        header.setAttribute(
            "aria-sort",
            isActive
                ? (descending ? "descending" : "ascending")
                : "none"
        );
    });
}

async function loadCategories() {
    if (!searchBox || !sortSelect || !pageSizeSelect || !categoryRows) {
        return;
    }

    const parameters = new URLSearchParams({
        search: searchBox.value,
        sort: currentSort,
        page: String(currentPage),
        pageSize: pageSizeSelect.value
    });

    const response = await fetch(
        `/Category/Index?${parameters.toString()}`,
        {
            headers: {
                "X-Requested-With": "XMLHttpRequest"
            }
        }
    );

    if (!response.ok) {
        throw new Error("Could not load categories.");
    }

    const data = await response.json();
    totalPages = Math.max(data.totalPages, 1);

    // If an action removed the last row on this page, show the previous page.
    if (data.items.length === 0 && currentPage > totalPages) {
        currentPage = totalPages;
        return loadCategories();
    }

    categoryRows.innerHTML = data.items.map(category => `
        <tr>
            <td>${escapeHtml(category.id)}</td>
            <td>${escapeHtml(category.name)}</td>
            <td>${escapeHtml(category.description)}</td>
            <td>
                <span class="badge ${category.isActive ? "bg-success" : "bg-secondary"}">
                    ${category.isActive ? "Active" : "Inactive"}
                </span>
            </td>
            <td>
                <a
                    class="btn btn-sm btn-outline-primary"
                    href="/Category/Edit/${encodeURIComponent(category.id)}">
                    Edit
                </a>

                ${category.isActive
            ? `<form
                           method="post"
                           action="/Category/Delete/${encodeURIComponent(category.id)}"
                           class="d-inline"
                           data-category-action
                           data-confirm="Deactivate this category?">
                           ${antiForgeryInput()}
                           <button type="submit" class="btn btn-sm btn-outline-warning">
                               Deactivate
                           </button>
                       </form>`
            : `<form
                           method="post"
                           action="/Category/Reactivate/${encodeURIComponent(category.id)}"
                           class="d-inline"
                           data-category-action>
                           ${antiForgeryInput()}
                           <button type="submit" class="btn btn-sm btn-success">
                               Reactivate
                           </button>
                       </form>`}

                <form
                    method="post"
                    action="/Category/DeletePermanently/${encodeURIComponent(category.id)}"
                    class="d-inline"
                    data-category-action
                    data-confirm="Permanently delete this category? Food items will not be deleted; categories with linked food items cannot be removed.">
                    ${antiForgeryInput()}
                    <button type="submit" class="btn btn-sm btn-outline-danger">
                        Delete permanently
                    </button>
                </form>
            </td>
        </tr>
    `).join("");

    if (pageInfo) {
        pageInfo.textContent =
            `Page ${data.page} of ${totalPages} (${data.totalItems} categories)`;
    }

    if (previousPage) {
        previousPage.disabled = currentPage <= 1;
    }

    if (nextPage) {
        nextPage.disabled = currentPage >= totalPages;
    }
}

// AJAX-submit Deactivate, Reactivate, and Delete permanently forms.
categoryRows?.addEventListener("submit", async event => {
    const form = event.target.closest("form[data-category-action]");

    if (!form) {
        return;
    }

    event.preventDefault();

    if (form.dataset.confirm && !window.confirm(form.dataset.confirm)) {
        return;
    }

    const button = form.querySelector("button[type='submit']");
    if (button) {
        button.disabled = true;
    }

    try {
        const response = await fetch(form.action, {
            method: "POST",
            headers: {
                "X-Requested-With": "XMLHttpRequest"
            },
            body: new FormData(form),
            credentials: "same-origin"
        });

        const result = await response.json();

        if (!response.ok || !result.success) {
            throw new Error(result.message || "The category action failed.");
        }

        await loadCategories();
        showActionMessage(result.message);
    } catch (error) {
        showActionMessage(
            error.message || "The category action failed. Please try again.",
            true
        );

        if (button) {
            button.disabled = false;
        }
    }
});

if (searchBox) {
    searchBox.addEventListener("input", () => {
        clearTimeout(debounceTimer);

        debounceTimer = setTimeout(() => {
            currentPage = 1;
            loadCategories().catch(error => {
                showActionMessage(error.message, true);
            });
        }, 300);
    });
}

if (sortSelect) {
    sortSelect.addEventListener("change", () => {
        currentSort = sortSelect.value;
        currentPage = 1;
        updateSortIndicators();

        loadCategories().catch(error => {
            showActionMessage(error.message, true);
        });
    });
}

if (pageSizeSelect) {
    pageSizeSelect.addEventListener("change", () => {
        currentPage = 1;

        loadCategories().catch(error => {
            showActionMessage(error.message, true);
        });
    });
}

if (previousPage) {
    previousPage.addEventListener("click", () => {
        if (currentPage > 1) {
            currentPage--;

            loadCategories().catch(error => {
                showActionMessage(error.message, true);
            });
        }
    });
}

if (nextPage) {
    nextPage.addEventListener("click", () => {
        if (currentPage < totalPages) {
            currentPage++;

            loadCategories().catch(error => {
                showActionMessage(error.message, true);
            });
        }
    });
}

function sortByHeader(header) {
    const column = header.dataset.sort;
    const activeColumn = currentSort.replace(/_desc$/, "");

    currentSort =
        activeColumn === column && !currentSort.endsWith("_desc")
            ? `${column}_desc`
            : column;

    currentPage = 1;
    updateSortIndicators();

    loadCategories().catch(error => {
        showActionMessage(error.message, true);
    });
}

sortableHeaders.forEach(header => {
    header.dataset.label = header.textContent.trim();
    header.style.cursor = "pointer";

    header.addEventListener("click", () => {
        sortByHeader(header);
    });

    header.addEventListener("keydown", event => {
        if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            sortByHeader(header);
        }
    });
});

updateSortIndicators();

loadCategories().catch(error => {
    showActionMessage(error.message, true);
});