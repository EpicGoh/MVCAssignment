"use strict";

const searchBox = document.getElementById("searchBox");
const categorySelect = document.getElementById("categorySelect");
const sortSelect = document.getElementById("sortSelect");
const pageSizeSelect = document.getElementById("pageSizeSelect");
const foodRows = document.getElementById("foodRows");
const previousPage = document.getElementById("previousPage");
const nextPage = document.getElementById("nextPage");
const pageInfo = document.getElementById("pageInfo");

let currentPage = 1;
let totalPages = 1;
let debounceTimer = null;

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
        sort: sortSelect.value,
        page: String(currentPage),
        pageSize: pageSizeSelect.value
    });

    const response = await fetch(
        `/FoodItem/Index?${parameters.toString()}`,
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

    foodRows.innerHTML = data.items.map(item => {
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
            loadFoodItems();
        }, 300);
    });
}

[categorySelect, sortSelect, pageSizeSelect].forEach(element => {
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

loadFoodItems();