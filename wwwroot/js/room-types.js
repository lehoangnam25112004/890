document.addEventListener("DOMContentLoaded", () => {
    const root = document.getElementById("room-type-management");
    if (!root) {
        return;
    }

    const searchForm = document.getElementById("room-type-search-form");
    const searchInput = document.getElementById("room-type-search");
    const statusFilter = document.getElementById("room-type-status-filter");
    const tableContainer = document.getElementById("room-type-table-container");
    const modalPlaceholder = document.getElementById("modal-placeholder");
    const message = document.getElementById("room-type-operation-message");
    let currentPage = Number(tableContainer.querySelector("[data-current-page]")?.dataset.currentPage || 1);

    function showMessage(text, isError) {
        message.textContent = text;
        message.classList.remove("d-none", "alert-success", "alert-danger");
        message.classList.add(isError ? "alert-danger" : "alert-success");
    }

    function clearMessage() {
        message.classList.add("d-none");
        message.textContent = "";
    }

    async function loadTable(page) {
        const url = new URL(root.dataset.tableUrl, window.location.origin);
        const searchTerm = searchInput.value.trim();
        const isActive = statusFilter.value;

        if (searchTerm) {
            url.searchParams.set("searchTerm", searchTerm);
        }
        if (isActive) {
            url.searchParams.set("isActive", isActive);
        }
        url.searchParams.set("page", String(page));

        const response = await fetch(url, {
            headers: { "X-Requested-With": "XMLHttpRequest" }
        });
        if (!response.ok) {
            throw new Error("Không thể tải danh sách hạng phòng.");
        }

        tableContainer.innerHTML = await response.text();
        currentPage = Number(tableContainer.querySelector("[data-current-page]")?.dataset.currentPage || 1);
    }

    async function openModal(url) {
        clearMessage();
        const response = await fetch(url, {
            headers: { "X-Requested-With": "XMLHttpRequest" }
        });
        if (!response.ok) {
            let result;
            try {
                result = await response.json();
            } catch {
                result = {};
            }
            throw new Error(result.message || "Không thể tải nội dung hạng phòng.");
        }

        modalPlaceholder.innerHTML = await response.text();
        const modalElement = modalPlaceholder.querySelector(".modal");
        if (!modalElement) {
            modalPlaceholder.replaceChildren();
            throw new Error("Nội dung hộp thoại không hợp lệ.");
        }

        modalElement.addEventListener("hidden.bs.modal", () => {
            if (modalPlaceholder.contains(modalElement)) {
                modalPlaceholder.replaceChildren();
            }
        }, { once: true });

        const form = modalElement.querySelector("form");
        if (form) {
            if (window.jQuery?.validator?.unobtrusive) {
                window.jQuery.validator.unobtrusive.parse(form);
            }
            form.addEventListener("submit", submitForm);
        }

        bootstrap.Modal.getOrCreateInstance(modalElement).show();
    }

    function showValidationErrors(form, errors) {
        const summary = form.querySelector("[data-valmsg-summary='true']");
        summary?.replaceChildren();
        form.querySelectorAll("[data-valmsg-for]").forEach((element) => {
            element.textContent = "";
        });

        for (const [field, messages] of Object.entries(errors || {})) {
            const text = messages.join(" ");
            if (!field) {
                if (summary) {
                    const list = document.createElement("ul");
                    for (const itemText of messages) {
                        const item = document.createElement("li");
                        item.textContent = itemText;
                        list.appendChild(item);
                    }
                    summary.appendChild(list);
                }
                continue;
            }

            const validationMessage = Array.from(form.querySelectorAll("[data-valmsg-for]"))
                .find((element) => element.dataset.valmsgFor.toLowerCase() === field.toLowerCase());
            if (validationMessage) {
                validationMessage.textContent = text;
            } else if (summary) {
                const list = summary.querySelector("ul") || document.createElement("ul");
                const item = document.createElement("li");
                item.textContent = text;
                list.appendChild(item);
                if (!list.parentElement) {
                    summary.appendChild(list);
                }
            }
        }
    }

    async function submitForm(event) {
        event.preventDefault();
        const form = event.currentTarget;
        if (window.jQuery?.validator && !window.jQuery(form).valid()) {
            return;
        }

        const submitButton = form.querySelector("button[type='submit']");
        if (submitButton) {
            submitButton.disabled = true;
        }

        try {
            const response = await fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            const responseText = await response.text();
            let result;
            try {
                result = responseText ? JSON.parse(responseText) : {};
            } catch {
                throw new Error("Máy chủ trả về phản hồi không hợp lệ.");
            }

            if (!response.ok) {
                if (response.status === 400 && result.errors) {
                    showValidationErrors(form, result.errors);
                }
                throw new Error(result.message || "Không thể hoàn tất thao tác.");
            }

            bootstrap.Modal.getInstance(form.closest(".modal"))?.hide();
            showMessage(result.message || "Đã cập nhật hạng phòng.", false);
            await loadTable(currentPage);
        } catch (error) {
            const modalMessage = form.querySelector("[data-modal-message]");
            if (modalMessage) {
                modalMessage.textContent = error.message || "Đã xảy ra lỗi.";
                modalMessage.classList.remove("d-none");
            } else {
                showMessage(error.message || "Đã xảy ra lỗi khi thao tác với hạng phòng.", true);
            }
        } finally {
            if (submitButton) {
                submitButton.disabled = false;
            }
        }
    }

    searchForm.addEventListener("submit", async (event) => {
        event.preventDefault();
        clearMessage();
        try {
            await loadTable(1);
        } catch (error) {
            showMessage(error.message, true);
        }
    });

    statusFilter.addEventListener("change", () => {
        searchForm.requestSubmit();
    });

    tableContainer.addEventListener("click", async (event) => {
        const target = event.target instanceof Element ? event.target.closest("a") : null;
        if (!target) {
            return;
        }

        const pageItem = target.closest(".page-item");
        if (pageItem?.classList.contains("disabled")) {
            event.preventDefault();
            return;
        }
        if (target.hasAttribute("data-page")) {
            event.preventDefault();
            clearMessage();
            try {
                await loadTable(Number(target.dataset.page));
            } catch (error) {
                showMessage(error.message, true);
            }
            return;
        }

        if (target.dataset.modalUrl) {
            event.preventDefault();
            try {
                await openModal(target.dataset.modalUrl);
            } catch (error) {
                showMessage(error.message, true);
            }
        }
    });

    root.addEventListener("click", async (event) => {
        const target = event.target instanceof Element
            ? event.target.closest("[data-modal-url]")
            : null;
        if (!target || tableContainer.contains(target)) {
            return;
        }

        try {
            await openModal(target.dataset.modalUrl);
        } catch (error) {
            showMessage(error.message, true);
        }
    });
});
