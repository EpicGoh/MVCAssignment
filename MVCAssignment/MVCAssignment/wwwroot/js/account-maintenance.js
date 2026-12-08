"use strict";

const rows = document.getElementById("accountRows");
const search = document.getElementById("accountSearch");
const pageSizeSelect = document.getElementById("accountPageSize");
const previous = document.getElementById("previousPage");
const next = document.getElementById("nextPage");
const pageInfo = document.getElementById("pageInfo");
let page = 1;
let totalPages = 1;
let sort = "username";
let direction = "asc";
let debounceTimer;

function escapeHtml(value) {
    const element = document.createElement("span");
    element.textContent = value ?? "";
    return element.innerHTML;
}

function tokenInput() {
    const token = document.querySelector("#antiForgeryForm input[name='__RequestVerificationToken']");
    return token ? `<input type="hidden" name="__RequestVerificationToken" value="${escapeHtml(token.value)}">` : "";
}

async function loadAccounts() {
    const query = new URLSearchParams({ search: search.value, sort, direction, page: String(page), pageSize: pageSizeSelect.value });
    const response = await fetch(`/Admin/Index?${query}`, { headers: { "X-Requested-With": "XMLHttpRequest" } });
    if (!response.ok) return;
    const data = await response.json();
    totalPages = Math.max(1, data.totalPages);
    page = data.page;
    rows.innerHTML = data.items.map(account => {
        const photo = account.profilePic
            ? `<img src="${escapeHtml(account.profilePic)}" alt="Profile picture" class="rounded-circle" style="width:42px;height:42px;object-fit:cover">`
            : `<span class="rounded-circle bg-secondary text-white d-inline-flex align-items-center justify-content-center" style="width:42px;height:42px">${escapeHtml((account.username || "?").charAt(0))}</span>`;
        const blocked = String(account.status).toLowerCase() === "blocked";
        return `<tr>
            <td>${account.userId}</td><td>${photo}</td><td>${escapeHtml(account.email)}</td>
            <td>${escapeHtml(account.username)}</td><td>${escapeHtml(account.phone || "—")}</td>
            <td>${escapeHtml(account.role)}</td>
            <td><span class="badge ${blocked ? "bg-danger" : "bg-success"}">${blocked ? "Blocked" : "Active"}</span></td>
            <td><form method="post" action="/Admin/ToggleBlock/${account.userId}" class="d-inline">
                ${tokenInput()}<button type="submit" class="btn btn-sm ${blocked ? "btn-outline-success" : "btn-outline-danger"}" onclick="return confirm('${blocked ? "Unblock" : "Block"} this account?')">${blocked ? "Unblock" : "Block"}</button>
            </form></td></tr>`;
    }).join("");
    if (!data.items.length) rows.innerHTML = '<tr><td colspan="8" class="text-center text-muted">No accounts found.</td></tr>';
    pageInfo.textContent = `Page ${page} of ${totalPages} (${data.totalItems} accounts)`;
    previous.disabled = page <= 1;
    next.disabled = page >= totalPages;
}

search.addEventListener("input", () => {
    clearTimeout(debounceTimer);
    debounceTimer = setTimeout(() => { page = 1; loadAccounts(); }, 300);
});
pageSizeSelect.addEventListener("change", () => { page = 1; loadAccounts(); });
document.querySelectorAll("[data-sort]").forEach(button => button.addEventListener("click", () => {
    const selected = button.dataset.sort;
    if (sort === selected) direction = direction === "asc" ? "desc" : "asc";
    else { sort = selected; direction = "asc"; }
    document.querySelectorAll("[data-sort]").forEach(item => item.textContent = item.dataset.sort === sort ? `${item.dataset.sort.toUpperCase()} ${direction === "asc" ? "▲" : "▼"}` : item.dataset.sort.toUpperCase());
    page = 1;
    loadAccounts();
}));
previous.addEventListener("click", () => { if (page > 1) { page--; loadAccounts(); } });
next.addEventListener("click", () => { if (page < totalPages) { page++; loadAccounts(); } });
loadAccounts();
