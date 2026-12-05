document.querySelectorAll(".food-thumbnail-button").forEach(button => {
    button.addEventListener("click", () => {
        const mainImage = document.getElementById("mainFoodImage");

        if (mainImage) {
            mainImage.src = button.dataset.image;
        }
    });
});

const quantityInput = document.getElementById("quantity");

function clampQuantity() {
    if (!quantityInput || quantityInput.disabled) {
        return;
    }

    const min = Number(quantityInput.min) || 1;
    const max = Number(quantityInput.max) || min;
    const value = Number(quantityInput.value) || min;

    quantityInput.value = Math.max(min, Math.min(max, value));
}

document.querySelectorAll(".quantity-step").forEach(button => {
    button.addEventListener("click", () => {
        if (!quantityInput || quantityInput.disabled) {
            return;
        }

        const step = Number(button.dataset.step) || 0;
        const current = Number(quantityInput.value) || 1;

        quantityInput.value = String(current + step);
        clampQuantity();
    });
});

if (quantityInput && !quantityInput.disabled) {
    quantityInput.addEventListener("change", clampQuantity);
}