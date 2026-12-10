"use strict";

const rows = document.getElementById("topSellingRows");
const sortableHeaders = document.querySelectorAll(".sortable-th");

let currentSort = "sales_desc";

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
        const label = header.dataset.label;
        const isActive = header.dataset.sort === activeColumn;

        header.textContent = isActive
            ? `${label} ${descending ? "↓" : "↑"}`
            : label;
    });
}

async function loadTopSelling() {
    if (!rows) {
        return;
    }

    const parameters = new URLSearchParams({ sort: currentSort });

    try {
        const response = await fetch(
            `/Home/TopSelling?${parameters.toString()}`,
            {
                headers: {
                    "X-Requested-With": "XMLHttpRequest"
                }
            });

        if (!response.ok) {
            console.error("Could not load top-selling items:", response.status);
            return;
        }

        const data = await response.json();
        const items = data.items ?? [];

        rows.innerHTML = items.map((food, index) => {
            const photo = food.primaryPhotoPath
                ? `<img src="${escapeHtml(food.primaryPhotoPath)}"
                        alt="${escapeHtml(food.name)}"
                        class="rounded"
                        style="width:64px;height:64px;object-fit:cover">`
                : `<div class="rounded bg-secondary-subtle d-flex
                             align-items-center justify-content-center"
                        style="width:64px;height:64px">
                        No photo
                   </div>`;

            const cartAction = Number(food.stockQty) > 0
                ? `<form action="/Cart/AddToCart" method="post">
                       ${antiForgeryInput()}
                       <input type="hidden" name="foodItemId"
                              value="${escapeHtml(food.id)}">
                       <input type="hidden" name="quantity" value="1">
                       <button type="submit" class="btn btn-primary btn-sm">
                           Add to Cart
                       </button>
                   </form>`
                : `<button type="button"
                           class="btn btn-secondary btn-sm"
                           disabled>
                       Sold Out
                   </button>`;

            return `
                <tr>
                    <th scope="row">${index + 1}</th>
                    <td>
                        <div class="d-flex align-items-center gap-3">
                            ${photo}
                            <span class="fw-semibold">
                                ${escapeHtml(food.name)}
                            </span>
                        </div>
                    </td>
                    <td>${escapeHtml(food.categoryName)}</td>
                    <td>${Number(food.price).toLocaleString(undefined, {
                style: "currency",
                currency: "USD"
            })}</td>
                    <td>
                        <span class="badge text-bg-primary">
                            ${Number(food.quantitySold)} sold
                        </span>
                    </td>
                    <td>
                        <div class="d-flex flex-wrap gap-2">
                            <a class="btn btn-outline-primary btn-sm"
                               href="/Home/Details/${encodeURIComponent(food.id)}">
                                Details
                            </a>
                            ${cartAction}
                        </div>
                    </td>
                </tr>
            `;
        }).join("");

        if (items.length === 0) {
            rows.innerHTML = `
                <tr>
                    <td colspan="6" class="text-center text-muted">
                        There are no completed sales yet.
                    </td>
                </tr>
            `;
        }
    } catch (error) {
        console.error("Error loading top-selling items:", error);
    }
}

function sortByHeader(header) {
    const column = header.dataset.sort;
    const activeColumn = currentSort.replace(/_desc$/, "");
    const descending = currentSort.endsWith("_desc");

    // Clicking an ascending column switches it to descending.
    // Clicking it again switches back to ascending.
    currentSort = activeColumn === column && !descending
        ? `${column}_desc`
        : column;

    updateSortIndicators();
    loadTopSelling();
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
loadTopSelling();