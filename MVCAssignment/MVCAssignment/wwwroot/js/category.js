"use strict";

const searchBox = document.getElementById("searchBox");
const sortSelect = document.getElementById("sortSelect");
const pageSizeSelect = document.getElementById("pageSizeSelect");
const categoryRows = document.getElementById("categoryRows");
const previousPage = document.getElementById("previousPage");
const nextPage = document.getElementById("nextPage");
const pageInfo = document.getElementById("pageInfo");

let currentPage = 1;
let totalPages = 1;
let debounceTimer = null;

function antiForgeryInput() {
    const token = document.querySelector(
        "#antiForgeryForm input[name='__RequestVerificationToken']");

    if (!token) {
        return "";
    }

    return `<input type="hidden"
                   name="__RequestVerificationToken"
                   value="${escapeHtml(token.value)}">`;
}

function escapeHtml(value) {
    const element = document.createElement("div");
    element.textContent = value ?? "";
    return element.innerHTML;
}

async function loadCategories() {
    if (!searchBox || !sortSelect || !pageSizeSelect || !categoryRows) {
        return;
    }

    const parameters = new URLSearchParams({
        search: searchBox.value,
        sort: sortSelect.value,
        page: String(currentPage),
        pageSize: pageSizeSelect.value
    });

    const response = await fetch(
        `/Category/Index?${parameters.toString()}`,
        {
            headers: {
                "X-Requested-With": "XMLHttpRequest"
            }
        });

    if (!response.ok) {
        return;
    }

    const data = await response.json();
    totalPages = Math.max(data.totalPages, 1);

    categoryRows.innerHTML = data.items.map(category => `
        <tr>
            <td>${escapeHtml(category.id)}</td>
            <td>${escapeHtml(category.name)}</td>
            <td>${escapeHtml(category.description)}</td>
            <td>
                <a class="btn btn-sm btn-outline-primary"
                   href="/Category/Edit/${encodeURIComponent(category.id)}">Edit</a>
                <form method="post"
                      action="/Category/Delete/${encodeURIComponent(category.id)}"
                      class="d-inline">
                    ${antiForgeryInput()}
                    <button type="submit"
                            class="btn btn-sm btn-outline-danger"
                            onclick="return confirm('Deactivate this category?')">
                        Deactivate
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

if (searchBox) {
    searchBox.addEventListener("input", () => {
        if (debounceTimer) {
            clearTimeout(debounceTimer);
        }

        debounceTimer = setTimeout(() => {
            currentPage = 1;
            loadCategories();
        }, 300);
    });
}

if (sortSelect) {
    sortSelect.addEventListener("change", () => {
        currentPage = 1;
        loadCategories();
    });
}

if (pageSizeSelect) {
    pageSizeSelect.addEventListener("change", () => {
        currentPage = 1;
        loadCategories();
    });
}

if (previousPage) {
    previousPage.addEventListener("click", () => {
        if (currentPage > 1) {
            currentPage--;
            loadCategories();
        }
    });
}

if (nextPage) {
    nextPage.addEventListener("click", () => {
        if (currentPage < totalPages) {
            currentPage++;
            loadCategories();
        }
    });
}

loadCategories();