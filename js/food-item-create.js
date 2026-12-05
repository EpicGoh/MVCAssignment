"use strict";

const photoInput = document.getElementById("photoInput");
const dropZone = document.getElementById("photoDropZone");
const preview = document.getElementById("photoPreview");

let selectedFiles = [];

if (photoInput && dropZone && preview) {
    photoInput.addEventListener("change", () => {
        selectedFiles = [...photoInput.files];
        syncInputFiles();
        renderPreview();
    });

    dropZone.addEventListener("dragover", event => {
        event.preventDefault();
        dropZone.classList.add("bg-light");
    });

    dropZone.addEventListener("dragleave", () => {
        dropZone.classList.remove("bg-light");
    });

    dropZone.addEventListener("drop", event => {
        event.preventDefault();
        dropZone.classList.remove("bg-light");

        const droppedImages = [...event.dataTransfer.files]
            .filter(file => file.type.startsWith("image/"));

        selectedFiles = [...selectedFiles, ...droppedImages];
        syncInputFiles();
        renderPreview();
    });

    function syncInputFiles() {
        const transfer = new DataTransfer();

        selectedFiles.forEach(file => transfer.items.add(file));
        photoInput.files = transfer.files;
    }

    function renderPreview() {
        preview.replaceChildren();

        selectedFiles.forEach((file, index) => {
            const card = document.createElement("div");
            card.className = "border rounded p-2";
            card.draggable = true;
            card.dataset.index = String(index);

            const image = document.createElement("img");
            image.src = URL.createObjectURL(file);
            image.alt = file.name;
            image.style.width = "130px";
            image.style.height = "100px";
            image.style.objectFit = "cover";

            const filename = document.createElement("div");
            filename.className = "small text-truncate";
            filename.style.maxWidth = "130px";
            filename.textContent = file.name;

            const rotateButton = document.createElement("button");
            rotateButton.type = "button";
            rotateButton.className = "btn btn-sm btn-outline-primary me-1 mt-2";
            rotateButton.textContent = "Rotate";

            rotateButton.addEventListener("click", async () => {
                try {
                    selectedFiles[index] = await rotateFile(selectedFiles[index]);
                    syncInputFiles();
                    renderPreview();
                } catch (error) {
                    console.error(error);
                    alert("Could not rotate this image.");
                }
            });

            const removeButton = document.createElement("button");
            removeButton.type = "button";
            removeButton.className = "btn btn-sm btn-outline-danger mt-2";
            removeButton.textContent = "Remove";

            removeButton.addEventListener("click", () => {
                selectedFiles.splice(index, 1);
                syncInputFiles();
                renderPreview();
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
                    event.dataTransfer.getData("text/plain"));
                const toIndex = Number(card.dataset.index);

                if (!Number.isInteger(fromIndex) ||
                    !Number.isInteger(toIndex) ||
                    fromIndex === toIndex ||
                    fromIndex < 0 ||
                    fromIndex >= selectedFiles.length ||
                    toIndex < 0 ||
                    toIndex >= selectedFiles.length) {
                    return;
                }

                const [movedFile] = selectedFiles.splice(fromIndex, 1);
                selectedFiles.splice(toIndex, 0, movedFile);

                syncInputFiles();
                renderPreview();
            });

            card.append(image, filename, document.createElement("br"));
            card.append(rotateButton, removeButton);
            preview.appendChild(card);
        });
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

                    const rotatedFile = new File(
                        [blob],
                        file.name.replace(/\.[^.]+$/, "") + ".jpg",
                        { type: "image/jpeg" }
                    );

                    resolve(rotatedFile);
                }, "image/jpeg", 0.9);
            };

            image.onerror = () => {
                URL.revokeObjectURL(objectUrl);
                reject(new Error("Could not read the image."));
            };

            image.src = objectUrl;
        });
    }
}