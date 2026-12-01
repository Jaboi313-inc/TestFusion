document.addEventListener("DOMContentLoaded", function () {
    const validationDetails = document.querySelector(".analysis-validation-details");
    const pdfTestSelector = document.getElementById("pdf-test-selector");
    const pdfTestCheckboxes = Array.from(document.querySelectorAll(".analysis-pdf-test-checkbox"));
    const pdfTestSelectorCount = document.getElementById("pdf-test-selector-count");
    const pdfSelectAllButton = document.getElementById("pdf-test-select-all");
    const pdfSelectNoneButton = document.getElementById("pdf-test-select-none");
    const pdfSelectRedButton = document.getElementById("pdf-test-select-red");
    const pdfSelectGreenOrWorseButton = document.getElementById("pdf-test-select-green-or-worse");
    const pdfDownloadButton = document.getElementById("pdf-download-button");
    const pdfTestColorLinks = document.querySelectorAll(".analysis-pdf-test-color-link");

    if (validationDetails) {
        document.addEventListener("click", function (event) {
            if (!validationDetails.open) {
                return;
            }

            if (!validationDetails.contains(event.target)) {
                validationDetails.removeAttribute("open");
            }
        });
    }

    function clearAnalysisHighlights() {
        const analysisTable = document.querySelector(".analysis-table");

        if (!analysisTable) {
            return;
        }

        analysisTable.classList.remove("analysis-has-highlight");
        analysisTable
            .querySelectorAll(
                ".analysis-highlight-row, " +
                ".analysis-highlight-column, " +
                ".analysis-highlight-target, " +
                ".analysis-highlight-target-first, " +
                ".analysis-highlight-target-last"
            )
            .forEach(element => {
                element.classList.remove(
                    "analysis-highlight-row",
                    "analysis-highlight-column",
                    "analysis-highlight-target",
                    "analysis-highlight-target-first",
                    "analysis-highlight-target-last"
                );
            });
    }

    function scrollToAnalysisTarget(targetId) {
        if (!targetId) {
            return;
        }

        const target = document.getElementById(targetId);
        const analysisTable = document.querySelector(".analysis-table");

        if (!target || !analysisTable) {
            return;
        }

        clearAnalysisHighlights();

        const targetCell = target.closest("td, th");
        const targetRow = target.closest("tr");

        if (!targetCell || !targetRow) {
            return;
        }

        const columnIndex = targetCell.cellIndex;
        let firstTestRow = targetRow;

        while (firstTestRow.previousElementSibling && !firstTestRow.classList.contains("test-header")) {
            firstTestRow = firstTestRow.previousElementSibling;
        }

        const testRows = [];
        let currentRow = firstTestRow;

        while (currentRow) {
            if (currentRow !== firstTestRow && currentRow.classList.contains("test-header")) {
                break;
            }

            testRows.push(currentRow);
            currentRow = currentRow.nextElementSibling;
        }

        testRows.forEach(row => {
            row.querySelectorAll("td, th").forEach(cell => {
                cell.classList.add("analysis-highlight-row");
            });
        });

        analysisTable.querySelectorAll("tr").forEach(row => {
            const cell = row.cells[columnIndex];

            if (cell) {
                cell.classList.add("analysis-highlight-column");
            }
        });

        const highlightedTargetCells = [];

        testRows.forEach(row => {
            const cell = row.cells[columnIndex];

            if (cell) {
                cell.classList.add("analysis-highlight-target");
                highlightedTargetCells.push(cell);
            }
        });

        if (highlightedTargetCells.length > 0) {
            highlightedTargetCells[0].classList.add("analysis-highlight-target-first");
            highlightedTargetCells[highlightedTargetCells.length - 1].classList.add("analysis-highlight-target-last");
        }

        analysisTable.classList.add("analysis-has-highlight");

        const navbar = document.querySelector("header");
        const tableHeader = analysisTable.querySelector("thead");
        const navbarHeight = navbar?.getBoundingClientRect().height ?? 0;
        const tableHeaderHeight = tableHeader?.getBoundingClientRect().height ?? 0;
        const firstTestRect = firstTestRow.getBoundingClientRect();
        const targetRect = targetCell.getBoundingClientRect();
        const topOffset = navbarHeight + tableHeaderHeight;
        const scrollTop = firstTestRect.top + window.scrollY - topOffset;
        const scrollLeft = targetRect.left + window.scrollX - (window.innerWidth / 2) + (targetRect.width / 2);

        window.scrollTo({
            top: Math.max(0, scrollTop),
            left: Math.max(0, scrollLeft),
            behavior: "smooth"
        });

        window.history.replaceState({}, "", `#${targetId}`);
    }

    const validationJumpButtons = document.querySelectorAll(".analysis-validation-jump");

    validationJumpButtons.forEach(button => {
        button.addEventListener("click", function (event) {
            event.preventDefault();

            scrollToAnalysisTarget(button.dataset.scrollTarget);

            const details = button.closest("details");

            if (details) {
                details.removeAttribute("open");
            }
        });
    });

    pdfTestColorLinks.forEach(button => {
        button.addEventListener("click", function (event) {
            event.preventDefault();
            event.stopPropagation();

            pdfTestSelector?.removeAttribute("open");
            scrollToAnalysisTarget(button.dataset.scrollTarget);
        });
    });

    const testDescriptionTitles = document.querySelectorAll(".analysis-test-title[data-test-description]");

    if (testDescriptionTitles.length > 0) {
        const tooltip = document.createElement("div");
        tooltip.id = "analysis-test-description-tooltip";
        tooltip.className = "analysis-test-description-tooltip";
        tooltip.setAttribute("role", "tooltip");
        tooltip.hidden = true;
        document.body.appendChild(tooltip);

        let activeTitle = null;
        let pinned = false;

        function positionDescriptionTooltip() {
            if (!activeTitle || tooltip.hidden) return;

            const rect = activeTitle.getBoundingClientRect();
            const width = tooltip.offsetWidth;
            const height = tooltip.offsetHeight;
            const left = Math.max(12, Math.min(rect.left, window.innerWidth - width - 12));
            const below = rect.bottom + 8;
            const top = below + height <= window.innerHeight - 12 ? below : Math.max(12, rect.top - height - 8);
            tooltip.style.left = `${left}px`;
            tooltip.style.top = `${top}px`;
        }

        function hideDescriptionTooltip() {
            if (activeTitle) {
                const button = activeTitle.querySelector(".analysis-test-info-button");
                if (button) {
                    button.setAttribute("aria-expanded", "false");
                    button.removeAttribute("aria-describedby");
                }
            }

            tooltip.hidden = true;
            activeTitle = null;
            pinned = false;
        }

        function showDescriptionTooltip(title, keepOpen = false) {
            const description = title.dataset.testDescription;
            if (!description) return;

            if (activeTitle && activeTitle !== title) hideDescriptionTooltip();
            activeTitle = title;
            pinned = keepOpen;
            tooltip.textContent = description;
            tooltip.hidden = false;
            const button = title.querySelector(".analysis-test-info-button");
            if (button) {
                button.setAttribute("aria-expanded", keepOpen ? "true" : "false");
                button.setAttribute("aria-describedby", tooltip.id);
            }
            positionDescriptionTooltip();
        }

        testDescriptionTitles.forEach(title => {
            if (!title.dataset.testDescription) return;
            const button = title.querySelector(".analysis-test-info-button");

            title.addEventListener("mouseenter", () => showDescriptionTooltip(title));
            title.addEventListener("mouseleave", () => { if (!pinned && !title.contains(document.activeElement)) hideDescriptionTooltip(); });

            if (button) {
                button.addEventListener("focus", () => showDescriptionTooltip(title));
                button.addEventListener("blur", () => { if (!pinned) hideDescriptionTooltip(); });
                button.addEventListener("click", event => {
                    event.stopPropagation();
                    if (activeTitle === title && pinned) hideDescriptionTooltip();
                    else showDescriptionTooltip(title, true);
                });
            }
        });

        document.addEventListener("pointerdown", event => {
            if (activeTitle && !activeTitle.contains(event.target)) hideDescriptionTooltip();
        });
        document.addEventListener("keydown", event => {
            if (event.key === "Escape") hideDescriptionTooltip();
        });
        window.addEventListener("scroll", positionDescriptionTooltip, true);
        window.addEventListener("resize", positionDescriptionTooltip);
    }

    document.addEventListener("click", function (event) {
        const analysisTable = document.querySelector(".analysis-table");

        if (!analysisTable || !analysisTable.classList.contains("analysis-has-highlight")) {
            return;
        }

        if (event.target.closest(".analysis-highlight-row")) {
            return;
        }

        if (event.target.closest(".analysis-validation-details")) {
            return;
        }

        if (event.target.closest("#backToLeftToast, #backToTopToast, #backToStartToast")) {
            return;
        }

        clearAnalysisHighlights();
    });

    const layoutSelect = document.getElementById("layoutMode");

    if (layoutSelect) {
        const storageKey = "analysisPdfLayoutMode";
        const savedLayout = sessionStorage.getItem(storageKey);

        if (savedLayout) {
            const optionExists = Array.from(layoutSelect.options).some(option => option.value === savedLayout);

            if (optionExists) {
                layoutSelect.value = savedLayout;
            }
        }

        layoutSelect.addEventListener("change", function () {
            sessionStorage.setItem(storageKey, layoutSelect.value);

            const url = new URL(window.location.href);
            url.searchParams.set("layoutMode", layoutSelect.value);
            window.history.replaceState({}, "", url);
        });
    }

    function updatePdfTestSelection() {
        const selectedCount = pdfTestCheckboxes.filter(checkbox => checkbox.checked).length;

        if (pdfTestSelectorCount) {
            pdfTestSelectorCount.textContent = `${selectedCount}/${pdfTestCheckboxes.length}`;
        }

        if (pdfDownloadButton) {
            pdfDownloadButton.disabled = selectedCount === 0;
        }
    }

    pdfTestCheckboxes.forEach(checkbox => {
        checkbox.addEventListener("change", updatePdfTestSelection);
    });

    if (pdfSelectAllButton) {
        pdfSelectAllButton.addEventListener("click", function () {
            pdfTestCheckboxes.forEach(checkbox => checkbox.checked = true);
            updatePdfTestSelection();
        });
    }

    if (pdfSelectNoneButton) {
        pdfSelectNoneButton.addEventListener("click", function () {
            pdfTestCheckboxes.forEach(checkbox => checkbox.checked = false);
            updatePdfTestSelection();
        });
    }

    function selectTestsByResult(selector) {
        pdfTestCheckboxes.forEach(checkbox => {
            const testRow = checkbox.closest(".analysis-pdf-test-selector-item");
            checkbox.checked = testRow?.querySelector(selector) != null;
        });
        updatePdfTestSelection();
    }

    if (pdfSelectRedButton) {
        pdfSelectRedButton.addEventListener("click", () => {
            selectTestsByResult(".result-1, .result-2, .result-3, .result-4, .result-7, .result-8");
        });
    }

    if (pdfSelectGreenOrWorseButton) {
        pdfSelectGreenOrWorseButton.addEventListener("click", () => {
            selectTestsByResult(".result-1, .result-2, .result-3, .result-4, .result-6, .result-7, .result-8");
        });
    }

    document.addEventListener("click", function (event) {
        if (!pdfTestSelector?.open || pdfTestSelector.contains(event.target)) {
            return;
        }

        pdfTestSelector.removeAttribute("open");
    });

    document.addEventListener("keydown", function (event) {
        if (event.key !== "Escape") {
            return;
        }

        clearAnalysisHighlights();

        if (validationDetails?.open) {
            validationDetails.removeAttribute("open");
        }

        if (pdfTestSelector?.open) {
            pdfTestSelector.removeAttribute("open");
        }
    });

    updatePdfTestSelection();
});