"use strict";

const foodItemElement = document.getElementById("foodItemId");
const savedPhotoList = document.getElementById("photoList");
const fileInput = document.getElementById("newPhotos");
const dropZone = document.getElementById("newPhotoDropZone");
const newPhotoPreview = document.getElementById("newPhotoPreview");
const tokenInput = document.querySelector(
    "#antiForgeryForm input[name='__RequestVerificationToken']"
);

const foodItemId = foodItemElement?.dataset.foodItemId;
const antiForgeryToken = tokenInput?.value ?? "";

let selectedFiles = [];
let draggedSavedCard = null;

function syncFileInput() {
    if (!fileInput) return;

    const transfer = new DataTransfer();

    for (const file of selectedFiles) {
        transfer.items.add(file);
    }

    fileInput.files = transfer.files;
}

function renderNewPhotoPreview() {
    if (!newPhotoPreview) return;

    newPhotoPreview.replaceChildren();

    selectedFiles.forEach((file, index) => {
        const card = document.createElement("div");
        card.className = "new-photo-card border rounded p-2";
        card.draggable = true;
        card.dataset.index = String(index);

        const viewport = document.createElement("div");
        viewport.className = "photo-viewport";

        const image = document.createElement("img");
        image.className = "new-photo-image";
        image.src = URL.createObjectURL(file);
        image.alt = file.name;

        const filename = document.createElement("div");
        filename.className = "small text-truncate mt-1";
        filename.title = file.name;
        filename.textContent = file.name;

        const rotateButton = document.createElement("button");
        rotateButton.type = "button";
        rotateButton.className = "btn btn-sm btn-outline-primary me-1 mt-2";
        rotateButton.textContent = "Rotate";

        rotateButton.addEventListener("click", async () => {
            try {
                selectedFiles[index] = await rotateFile(selectedFiles[index]);
                syncFileInput();
                renderNewPhotoPreview();
            } catch (error) {
                console.error(error);
                alert("Could not rotate this selected image.");
            }
        });

        const removeButton = document.createElement("button");
        removeButton.type = "button";
        removeButton.className = "btn btn-sm btn-outline-danger mt-2";
        removeButton.textContent = "Remove";

        removeButton.addEventListener("click", () => {
            selectedFiles.splice(index, 1);
            syncFileInput();
            renderNewPhotoPreview();
        });

        card.addEventListener("dragstart", event => {
            event.dataTransfer.setData("text/plain", String(index));
            event.dataTransfer.effectAllowed = "move";
        });

        card.addEventListener("dragover", event => {
            event.preventDefault();
        });

        card.addEventListener("drop", event => {
            event.preventDefault();

            const fromIndex = Number(
                event.dataTransfer.getData("text/plain")
            );
            const toIndex = Number(card.dataset.index);

            if (!Number.isInteger(fromIndex) ||
                !Number.isInteger(toIndex) ||
                fromIndex < 0 ||
                fromIndex >= selectedFiles.length ||
                toIndex < 0 ||
                toIndex >= selectedFiles.length ||
                fromIndex === toIndex) {
                return;
            }

            const [movedFile] = selectedFiles.splice(fromIndex, 1);
            selectedFiles.splice(toIndex, 0, movedFile);

            syncFileInput();
            renderNewPhotoPreview();
        });

        viewport.appendChild(image);
        card.append(viewport, filename, document.createElement("br"));
        card.append(rotateButton, removeButton);
        newPhotoPreview.appendChild(card);
    });
}

function addFiles(files) {
    const images = [...files].filter(file => file.type.startsWith("image/"));

    selectedFiles = [...selectedFiles, ...images];
    syncFileInput();
    renderNewPhotoPreview();
}

function rotateFile(file) {
    return new Promise((resolve, reject) => {
        const image = new Image();
        const objectUrl = URL.createObjectURL(file);

        image.onload = () => {
            const canvas = document.createElement("canvas");
            const context = canvas.getContext("2d");

            if (!context) {
                URL.revokeObjectURL(objectUrl);
                reject(new Error("Canvas is unavailable."));
                return;
            }

            canvas.width = image.height;
            canvas.height = image.width;

            context.translate(canvas.width / 2, canvas.height / 2);
            context.rotate(Math.PI / 2);
            context.drawImage(
                image,
                -image.width / 2,
                -image.height / 2
            );

            canvas.toBlob(blob => {
                URL.revokeObjectURL(objectUrl);

                if (!blob) {
                    reject(new Error("Could not create rotated image."));
                    return;
                }

                resolve(new File(
                    [blob],
                    file.name.replace(/\.[^.]+$/, "") + ".jpg",
                    { type: "image/jpeg" }
                ));
            }, "image/jpeg", 0.9);
        };

        image.onerror = () => {
            URL.revokeObjectURL(objectUrl);
            reject(new Error("Could not read the image."));
        };

        image.src = objectUrl;
    });
}

if (fileInput) {
    fileInput.addEventListener("change", () => {
        addFiles(fileInput.files);
    });
}

if (dropZone) {
    dropZone.addEventListener("dragover", event => {
        event.preventDefault();
        dropZone.classList.add("drag-over");
    });

    dropZone.addEventListener("dragleave", () => {
        dropZone.classList.remove("drag-over");
    });

    dropZone.addEventListener("drop", event => {
        event.preventDefault();
        dropZone.classList.remove("drag-over");
        addFiles(event.dataTransfer.files);
    });
}

if (savedPhotoList && foodItemId) {
    savedPhotoList.addEventListener("dragstart", event => {
        const card = event.target.closest(".saved-photo-card");

        if (card) {
            draggedSavedCard = card;
            event.dataTransfer.effectAllowed = "move";
        }
    });

    savedPhotoList.addEventListener("dragover", event => {
        event.preventDefault();

        const target = event.target.closest(".saved-photo-card");

        if (!draggedSavedCard || !target || target === draggedSavedCard) {
            return;
        }

        const bounds = target.getBoundingClientRect();
        const insertAfter = event.clientX > bounds.left + bounds.width / 2;

        savedPhotoList.insertBefore(
            draggedSavedCard,
            insertAfter ? target.nextSibling : target
        );
    });

    savedPhotoList.addEventListener("dragend", async () => {
        draggedSavedCard = null;

        const photoIds = [
            ...savedPhotoList.querySelectorAll(".saved-photo-card")
        ].map(card => Number(card.dataset.photoId));

        if (photoIds.length === 0 ||
            photoIds.some(id => !Number.isInteger(id))) {
            return;
        }

        const response = await fetch(
            `/FoodItem/ReorderPhotos?id=${encodeURIComponent(foodItemId)}`,
            {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": antiForgeryToken
                },
                body: JSON.stringify({ photoIds })
            }
        );

        if (!response.ok) {
            alert("Could not save the photo order.");
        }
    });

    savedPhotoList.addEventListener("click", async event => {
        const button = event.target.closest("button");
        const card = button?.closest(".saved-photo-card");

        if (!button || !card) return;

        const photoId = card.dataset.photoId;
        const photoPath = card.dataset.photoPath;
        const image = card.querySelector(".saved-photo-image");

        if (button.classList.contains("zoom-in") && image) {
            const current = Number(image.dataset.zoom ?? "1");
            const next = Math.min(current + 0.2, 3);

            image.dataset.zoom = String(next);
            image.style.transform = `scale(${next})`;
            return;
        }

        if (button.classList.contains("zoom-out") && image) {
            const current = Number(image.dataset.zoom ?? "1");
            const next = Math.max(current - 0.2, 1);

            image.dataset.zoom = String(next);
            image.style.transform = `scale(${next})`;
            return;
        }

        if (button.classList.contains("rotate-saved-photo")) {
            button.disabled = true;

            try {
                const url = new URL(
                    "/FoodItem/RotatePhoto",
                    window.location.origin
                );
                url.searchParams.set("id", foodItemId);
                url.searchParams.set("photoId", photoId);

                const response = await fetch(url, {
                    method: "POST",
                    headers: {
                        "RequestVerificationToken": antiForgeryToken
                    }
                });

                if (!response.ok) {
                    const error = await response.text();
                    console.error("Rotate failed:", response.status, error);
                    alert(`Could not rotate the photo (HTTP ${response.status}).`);
                    return;
                }

                if (image && photoPath) {
                    image.src = `${photoPath}?v=${Date.now()}`;
                }
            } catch (error) {
                console.error(error);
                alert("A network error occurred while rotating the photo.");
            } finally {
                button.disabled = false;
            }

            return;
        }

        if (button.classList.contains("delete-saved-photo")) {
            if (!confirm("Delete this saved photo?")) return;

            button.disabled = true;

            try {
                const url = new URL(
                    "/FoodItem/DeletePhoto",
                    window.location.origin
                );
                url.searchParams.set("id", foodItemId);
                url.searchParams.set("photoId", photoId);

                const response = await fetch(url, {
                    method: "POST",
                    headers: {
                        "RequestVerificationToken": antiForgeryToken
                    }
                });

                if (!response.ok) {
                    const error = await response.text();
                    console.error("Delete failed:", response.status, error);
                    alert(`Could not delete the photo (HTTP ${response.status}).`);
                    button.disabled = false;
                    return;
                }

                card.remove();
            } catch (error) {
                console.error(error);
                alert("A network error occurred while deleting the photo.");
                button.disabled = false;
            }
        }
    });
}