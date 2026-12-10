"use strict";

const searchBox = document.getElementById("searchBox");
const categorySelect = document.getElementById("categorySelect");
const sortSelect = document.getElementById("sortSelect");
const pageSizeSelect = document.getElementById("pageSizeSelect");
const foodRows = document.getElementById("foodRows");
const previousPage = document.getElementById("previousPage");
const nextPage = document.getElementById("nextPage");
const pageInfo = document.getElementById("pageInfo");
const sortableHeaders = document.querySelectorAll(".sortable-th");

let currentPage = 1;
let totalPages = 1;
let debounceTimer = null;

// Keep header sorting separate from the dropdown options.
let currentSort = sortSelect?.value || "name";

function escapeHtml(value) {
    const element = document.createElement("div");
    element.textContent = value ?? "";
    return element.innerHTML;
}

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

function updateSortIndicators() {
    const activeColumn = currentSort.replace(/_desc$/, "");
    const descending = currentSort.endsWith("_desc");

    sortableHeaders.forEach(header => {
        const isActive = header.dataset.sort === activeColumn;
        const label = header.dataset.label;

        header.textContent = isActive
            ? `${label} ${descending ? "↓" : "↑"}`
            : label;

        header.setAttribute(
            "aria-sort",
            isActive
                ? (descending ? "descending" : "ascending")
                : "none");
    });
}

async function loadFoodItems() {
    if (!searchBox ||
        !categorySelect ||
        !sortSelect ||
        !pageSizeSelect ||
        !foodRows) {
        return;
    }

    const parameters = new URLSearchParams({
        search: searchBox.value,
        categoryId: categorySelect.value,
        sort: currentSort,
        page: String(currentPage),
        pageSize: pageSizeSelect.value
    });

    try {
        const response = await fetch(
            `/FoodItem/Index?${parameters.toString()}`,
            {
                headers: {
                    "X-Requested-With": "XMLHttpRequest"
                }
            });

        if (!response.ok) {
            console.error("Could not load food items:", response.status);
            return;
        }

        const data = await response.json();
        totalPages = Math.max(Number(data.totalPages) || 1, 1);

        foodRows.innerHTML = (data.items ?? []).map(item => {
            const photo = item.primaryPhoto
                ? `<img src="${escapeHtml(item.primaryPhoto)}"
                        alt="${escapeHtml(item.name)}"
                        style="width:60px;height:60px;object-fit:cover">`
                : "No photo";

            return `
                <tr>
                    <td>${photo}</td>
                    <td>${escapeHtml(item.id)}</td>
                    <td>${escapeHtml(item.name)}</td>
                    <td>${escapeHtml(item.categoryName)}</td>
                    <td>${Number(item.price).toFixed(2)}</td>
                    <td>${Number(item.stockQty)}</td>
                    <td>
                        <a class="btn btn-sm btn-outline-info"
                           href="/FoodItem/Details/${encodeURIComponent(item.id)}">
                            Details
                        </a>
                        <a class="btn btn-sm btn-outline-primary"
                           href="/FoodItem/Edit/${encodeURIComponent(item.id)}">
                            Edit
                        </a>
                        <form method="post"
                              action="/FoodItem/Delete/${encodeURIComponent(item.id)}"
                              class="d-inline">
                            ${antiForgeryInput()}
                            <button type="submit"
                                    class="btn btn-sm btn-outline-danger"
                                    onclick="return confirm('Delete this food item?')">
                                Delete
                            </button>
                        </form>
                    </td>
                </tr>
            `;
        }).join("");

        if (pageInfo) {
            pageInfo.textContent =
                `Page ${data.page} of ${totalPages} (${data.totalItems} items)`;
        }

        if (previousPage) {
            previousPage.disabled = Number(data.page) <= 1;
        }

        if (nextPage) {
            nextPage.disabled = Number(data.page) >= totalPages;
        }
    } catch (error) {
        console.error("Error loading food items:", error);
    }
}

function sortByHeader(header) {
    const column = header.dataset.sort;
    const activeColumn = currentSort.replace(/_desc$/, "");
    const currentlyDescending = currentSort.endsWith("_desc");

    // First click sorts ascending; clicking the same header again reverses it.
    if (activeColumn === column && !currentlyDescending) {
        currentSort = `${column}_desc`;
    } else {
        currentSort = column;
    }

    currentPage = 1;
    updateSortIndicators();
    loadFoodItems();
}

if (searchBox) {
    searchBox.addEventListener("input", () => {
        clearTimeout(debounceTimer);

        debounceTimer = setTimeout(() => {
            currentPage = 1;
            loadFoodItems();
        }, 300);
    });
}

if (sortSelect) {
    sortSelect.addEventListener("change", () => {
        currentSort = sortSelect.value;
        currentPage = 1;
        updateSortIndicators();
        loadFoodItems();
    });
}

[categorySelect, pageSizeSelect].forEach(element => {
    if (element) {
        element.addEventListener("change", () => {
            currentPage = 1;
            loadFoodItems();
        });
    }
});

if (previousPage) {
    previousPage.addEventListener("click", () => {
        if (currentPage > 1) {
            currentPage--;
            loadFoodItems();
        }
    });
}

if (nextPage) {
    nextPage.addEventListener("click", () => {
        if (currentPage < totalPages) {
            currentPage++;
            loadFoodItems();
        }
    });
}

sortableHeaders.forEach(header => {
    header.dataset.label = header.textContent.trim();
    header.style.cursor = "pointer";

    header.addEventListener("click", () => sortByHeader(header));

    header.addEventListener("keydown", event => {
        if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            sortByHeader(header);
        }
    });
});

updateSortIndicators();
loadFoodItems();