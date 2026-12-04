const searchBox = document.getElementById("searchBox");
const categorySelect = document.getElementById("categorySelect");
const sortSelect = document.getElementById("sortSelect");
const pageSizeSelect = document.getElementById("pageSizeSelect");
const foodGrid = document.getElementById("foodGrid");
const previousPage = document.getElementById("previousPage");
const nextPage = document.getElementById("nextPage");
const pageInfo = document.getElementById("pageInfo");

let currentPage = 1;
let totalPages = 1;
let searchTimer;

function escapeHtml(value) {
    const element = document.createElement("div");
    element.textContent = value ?? "";
    return element.innerHTML;
}

function formatPrice(value) {
    return new Intl.NumberFormat(undefined, {
        style: "currency",
        currency: "USD"
    }).format(value);
}

async function loadFoods() {
    const parameters = new URLSearchParams({
        search: searchBox.value,
        categoryId: categorySelect.value,
        sort: sortSelect.value,
        page: String(currentPage),
        pageSize: pageSizeSelect.value
    });

    const response = await fetch(`/Home/Index?${parameters}`, {
        headers: { "X-Requested-With": "XMLHttpRequest" }
    });

    if (!response.ok) {
        foodGrid.innerHTML = '<p class="text-danger">Unable to load menu.</p>';
        return;
    }

    const data = await response.json();
    totalPages = Math.max(data.totalPages, 1);

    if (categorySelect.options.length === 1) {
        data.categories.forEach(category => {
            categorySelect.add(new Option(category.name, category.id));
        });
    }

    foodGrid.innerHTML = data.items.map(item => {
        const soldOut = item.stockQty === 0;

        const photo = item.primaryPhoto
            ? `<img src="${escapeHtml(item.primaryPhoto)}"
                    class="card-img-top"
                    alt="${escapeHtml(item.name)}"
                    style="height:220px;object-fit:cover">`
            : '<div class="card-img-top bg-secondary-subtle" style="height:220px"></div>';

        return `
            <div class="col-sm-6 col-lg-4">
                <div class="card h-100 ${soldOut ? "border-danger" : ""}">
                    ${photo}
                    <div class="card-body">
                        <h5 class="card-title">${escapeHtml(item.name)}</h5>
                        <p class="text-muted mb-1">${escapeHtml(item.categoryName)}</p>
                        <p class="fw-bold mb-2">${formatPrice(item.price)}</p>
                        ${soldOut
                ? '<span class="badge text-bg-danger">Sold out</span>'
                : `<span class="badge text-bg-success">${item.stockQty} in stock</span>`}
                        <button class="btn btn-sm btn-outline-primary float-end"
                                onclick="showDetails('${escapeHtml(item.id)}')">
                            Details
                        </button>
                    </div>
                </div>
            </div>`;
    }).join("") || '<div class="col-12"><p class="text-muted">No food items found.</p></div>';

    pageInfo.textContent = `Page ${data.page} of ${totalPages}`;
    previousPage.disabled = data.page <= 1;
    nextPage.disabled = data.page >= totalPages;
}

async function showDetails(id) {
    const response = await fetch(
        `/Home/Details/${encodeURIComponent(id)}`,
        { headers: { "X-Requested-With": "XMLHttpRequest" } });

    if (!response.ok) return;

    const item = await response.json();
    const soldOut = item.stockQty === 0;

    document.getElementById("detailsModalTitle").textContent = item.name;
    document.getElementById("detailsModalBody").innerHTML = `
        ${item.photos.map(photo =>
        `<img src="${escapeHtml(photo)}" class="img-fluid mb-2 me-2"
                  alt="${escapeHtml(item.name)}"
                  style="width:220px;height:180px;object-fit:cover">`
    ).join("")}
        <p>${escapeHtml(item.description)}</p>
        <p><strong>Category:</strong> ${escapeHtml(item.categoryName)}</p>
        <p><strong>Price:</strong> ${formatPrice(item.price)}</p>
        <p>${soldOut
            ? '<strong class="text-danger">Sold out</strong>'
            : `<strong>Stock:</strong> ${item.stockQty}`}</p>
    `;

    bootstrap.Modal.getOrCreateInstance(
        document.getElementById("detailsModal")).show();
}

searchBox.addEventListener("input", () => {
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => {
        currentPage = 1;
        loadFoods();
    }, 300);
});

categorySelect.addEventListener("change", () => {
    currentPage = 1;
    loadFoods();
});

sortSelect.addEventListener("change", () => {
    currentPage = 1;
    loadFoods();
});

pageSizeSelect.addEventListener("change", () => {
    currentPage = 1;
    loadFoods();
});

previousPage.addEventListener("click", () => {
    if (currentPage > 1) {
        currentPage--;
        loadFoods();
    }
});

nextPage.addEventListener("click", () => {
    if (currentPage < totalPages) {
        currentPage++;
        loadFoods();
    }
});

window.showDetails = function (id) {
    window.location.href =
        `/Home/Details/${encodeURIComponent(id)}`;
};

loadFoods();