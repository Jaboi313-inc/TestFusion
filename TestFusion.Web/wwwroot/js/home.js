document.addEventListener("DOMContentLoaded", function () {
    const config = document.getElementById("home-js-config");
    const testResultsList = document.getElementById("test-results-list");

    if (!config || !testResultsList) {
        return;
    }

    const credentialsDialog = document.getElementById("carbonx-credentials-dialog");
    const refreshButton = document.getElementById("refresh-reports");
    const promptKey = "TestFusion.CarbonXCredentialsPromptShown";
    let hasCarbonXCredentials = null;
    let credentialsPromptShown = false;
    try { credentialsPromptShown = sessionStorage.getItem(promptKey) === "true"; } catch { }
    const showCredentialsDialog = (force = false) => {
        if (!credentialsDialog || credentialsDialog.open || (!force && credentialsPromptShown)) { return; }
        credentialsDialog.showModal();
        credentialsPromptShown = true;
        try { sessionStorage.setItem(promptKey, "true"); } catch { }
    };
    const updateCredentials = configured => {
        hasCarbonXCredentials = configured;
        if (refreshButton) { refreshButton.disabled = configured !== true; }
        if (configured === true) {
            credentialsPromptShown = false;
            try { sessionStorage.removeItem(promptKey); } catch { }
        } else if (configured === false) { showCredentialsDialog(); }
    };
    if (credentialsDialog?.dataset.open === "true") {
        updateCredentials(false);
        showCredentialsDialog(true);
    }
    document.getElementById("refresh-form")?.addEventListener("submit", event => {
        if (hasCarbonXCredentials !== true) {
            event.preventDefault();
            if (hasCarbonXCredentials === false) { showCredentialsDialog(true); }
        }
    });

    const synchronizationStatus = document.getElementById("synchronization-status");
    if (synchronizationStatus) {
        const refreshStatus = async () => {
            if (!document.hidden) {
                try {
                    const response = await fetch(synchronizationStatus.dataset.url, { cache: "no-store", signal: AbortSignal.timeout(10000) });
                    if (!response.ok) { throw new Error("Synchronization status unavailable"); }
                    const result = await response.json();
                    updateCredentials(result.hasCarbonXCredentials);
                    if (result.databaseUnavailable) { window.TestFusionDatabase?.show(false); }
                    if (synchronizationStatus.textContent !== result.text) { synchronizationStatus.textContent = result.text; }
                } catch {
                    updateCredentials(null);
                    if (synchronizationStatus.textContent !== synchronizationStatus.dataset.unavailable) {
                        synchronizationStatus.textContent = synchronizationStatus.dataset.unavailable;
                    }
                }
            }
            window.setTimeout(refreshStatus, 5000);
        };
        refreshStatus();
    }

    const checkboxes = document.querySelectorAll('input[type="checkbox"][name="selectedIds"]');
    const selectAllSameButtons = document.querySelectorAll(".select-all-same");
    const selectTimeGroupButtons = document.querySelectorAll(".select-time-group");
    const clearSelectedButton = document.getElementById("clear-selected");
    const generateAnalysisButton = document.getElementById("generate-analysis");
    const sortButtons = document.querySelectorAll(".sort-button");
    const resetSortButton = document.getElementById("reset-sort");
    const filterToggleButton = document.getElementById("filter-toggle");
    const filterToggleIndicator = document.getElementById("filter-toggle-indicator");
    const filterPanel = document.getElementById("filter-panel");
    const filterInputs = document.querySelectorAll("#filter-panel .filter-input");
    const applyFiltersButton = document.getElementById("apply-filters");
    const clearFiltersButton = document.getElementById("clear-filters");
    const hasAppliedFilters = config.dataset.hasAppliedFilters === "true";
    const clearFiltersUrl = config.dataset.clearFiltersUrl;
    const differentPartNumberMessage = config.dataset.differentPartNumberMessage;

    let selectedPartNumber = null;
    let currentSortColumn = null;
    let currentSortDirection = "asc";

    const originalRows = Array.from(testResultsList.querySelectorAll(".data-row"));
    const selectionPanel = document.getElementById("injector-selection-panel");
    const originalActions = document.getElementById("original-selection-actions");
    const panelCount = document.getElementById("injector-selection-count");
    const panelClear = document.getElementById("panel-clear-selected");
    const panelGenerate = document.getElementById("panel-generate-analysis");
    const selectedList = document.getElementById("injector-selected-list");
    const dragHandle = document.getElementById("injector-drag-handle");
    const resetPosition = document.getElementById("injector-reset-position");
    const positionKey = "TestFusion.InjectorPanelPosition";
    let dragPosition = null;
    let drag = null;
    try { dragPosition = JSON.parse(localStorage.getItem(positionKey) || "null"); } catch { }

    function updatePanelVisibility() {
        if (!selectionPanel || !originalActions) { return; }
        const hasSelection = getCheckboxesInCurrentOrder().some(checkbox => checkbox.checked);
        const rect = originalActions.getBoundingClientRect();
        const navBottom = document.querySelector(".nav-bar")?.getBoundingClientRect().bottom ?? 0;
        selectionPanel.style.setProperty("--injector-navbar-height", `${Math.max(0, navBottom)}px`);
        const originalsVisible = rect.top >= navBottom && rect.bottom <= window.innerHeight && rect.left >= 0 && rect.right <= window.innerWidth;
        selectionPanel.hidden = !hasSelection || (selectionPanel.dataset.mode !== "SelectionSidebar" && originalsVisible);
        if (!selectionPanel.hidden && selectionPanel.dataset.mode === "Draggable") { applyDragPosition(); }
    }

    function updateSelectionPanel() {
        if (!selectionPanel) { return; }
        const selected = getCheckboxesInCurrentOrder().filter(checkbox => checkbox.checked);
        panelCount.textContent = selected.length;
        panelClear.disabled = clearSelectedButton.disabled;
        panelGenerate.disabled = generateAnalysisButton.disabled;
        if (selectedList) {
            const focusedId = document.activeElement?.dataset?.removeId;
            selectedList.replaceChildren();
            selected.forEach((checkbox, index) => {
                const li = document.createElement("li");
                const label = document.createElement("span");
                const row = checkbox.closest(".data-row");
                const cells = Array.from(row.querySelectorAll(".injector-column-value"));
                const identifiers = cells.filter(cell => ["partnumber", "serialnumber", "datetime", "brand", "type"].includes(cell.dataset.column));
                const values = (identifiers.length ? identifiers : cells).map(cell => cell.textContent.trim()).filter(Boolean);
                label.textContent = `${index + 1}. ${values.join(" · ") || checkbox.value}`;
                const remove = document.createElement("button");
                remove.type = "button";
                remove.dataset.removeId = checkbox.value;
                remove.textContent = selectedList.dataset.removeSymbol;
                remove.setAttribute("aria-label", `${selectedList.dataset.removeLabel}: ${label.textContent}`);
                remove.addEventListener("click", () => { checkbox.checked = false; updateSelection(); });
                li.append(label, remove);
                selectedList.append(li);
                if (focusedId === checkbox.value) { remove.focus(); }
            });
        }
        updatePanelVisibility();
    }

    function applyDragPosition() {
        if (!selectionPanel || !dragPosition || !Number.isFinite(dragPosition.x) || !Number.isFinite(dragPosition.y)) { return; }
        const navBottom = Math.max(0, document.querySelector(".nav-bar")?.getBoundingClientRect().bottom ?? 0);
        const x = Math.max(8, Math.min(dragPosition.x, window.innerWidth - selectionPanel.offsetWidth - 8));
        const y = Math.max(navBottom + 8, Math.min(dragPosition.y, window.innerHeight - selectionPanel.offsetHeight - 8));
        Object.assign(selectionPanel.style, { left: `${x}px`, top: `${y}px`, bottom: "auto", transform: "none" });
    }

    panelClear?.addEventListener("click", () => clearSelectedButton.click());
    panelGenerate?.addEventListener("click", () => generateAnalysisButton.click());
    window.addEventListener("scroll", updatePanelVisibility, { passive: true });
    window.addEventListener("resize", updatePanelVisibility);
    if (originalActions && typeof IntersectionObserver !== "undefined") { new IntersectionObserver(updatePanelVisibility, { threshold: [0, 1] }).observe(originalActions); }
    dragHandle?.addEventListener("pointerdown", event => {
        if (event.button !== 0) { return; }
        const rect = selectionPanel.getBoundingClientRect();
        drag = { x: event.clientX - rect.left, y: event.clientY - rect.top };
        dragHandle.setPointerCapture(event.pointerId);
    });
    dragHandle?.addEventListener("pointermove", event => {
        if (!drag) { return; }
        dragPosition = { x: event.clientX - drag.x, y: event.clientY - drag.y };
        applyDragPosition();
    });
    function finishDrag() {
        if (!drag) { return; }
        drag = null;
        try { localStorage.setItem(positionKey, JSON.stringify(dragPosition)); } catch { }
    }
    dragHandle?.addEventListener("pointerup", finishDrag);
    dragHandle?.addEventListener("pointercancel", finishDrag);
    dragHandle?.addEventListener("lostpointercapture", finishDrag);
    resetPosition?.addEventListener("click", () => {
        dragPosition = null;
        selectionPanel.removeAttribute("style");
        updatePanelVisibility();
        try { localStorage.removeItem(positionKey); } catch { }
    });

    function getCheckboxesInCurrentOrder() {
        return Array.from(document.querySelectorAll('input[type="checkbox"][name="selectedIds"]'));
    }

    function updateSelection() {
        updateSelectionState();
        updateSelectionPanel();
    }

    function updateSelectionState() {
        const currentCheckboxes = getCheckboxesInCurrentOrder();
        const selected = currentCheckboxes.filter(checkbox => checkbox.checked);

        selectAllSameButtons.forEach(button => {
            button.style.display = "none";
        });

        selectTimeGroupButtons.forEach(button => {
            button.style.display = "none";
        });

        if (selected.length === 0) {
            selectedPartNumber = null;

            if (generateAnalysisButton) {
                generateAnalysisButton.disabled = true;
            }

            if (clearSelectedButton) {
                clearSelectedButton.disabled = true;
            }

            return;
        }

        if (clearSelectedButton) {
            clearSelectedButton.disabled = false;
        }

        const partNumbers = [...new Set(selected.map(checkbox => checkbox.dataset.partnumber))];

        if (partNumbers.length !== 1) {
            if (generateAnalysisButton) {
                generateAnalysisButton.disabled = true;
            }

            return;
        }

        selectedPartNumber = partNumbers[0];

        if (generateAnalysisButton) {
            generateAnalysisButton.disabled = false;
        }

        const samePartNumberCheckboxes = currentCheckboxes.filter(
            checkbox => checkbox.dataset.partnumber === selectedPartNumber
        );

        const allSamePartNumberSelected = samePartNumberCheckboxes.every(checkbox => checkbox.checked);
        const firstSelected = selected[0];
        const row = firstSelected.closest(".data-row");

        if (!row) {
            return;
        }

        if (!allSamePartNumberSelected) {
            const selectAllButton = row.querySelector(".select-all-same");

            if (selectAllButton) {
                const countElement = selectAllButton.querySelector(".select-all-count");

                if (countElement) {
                    countElement.textContent = samePartNumberCheckboxes.length;
                }

                selectAllButton.style.display = "inline-flex";
            }
        }

        const availableTimeGroups = new Set(
            samePartNumberCheckboxes.map(checkbox => checkbox.dataset.timegroup)
        );

        if (availableTimeGroups.size <= 1) {
            return;
        }

        const selectedTimeGroups = new Set(selected.map(checkbox => checkbox.dataset.timegroup));

        if (selectedTimeGroups.size !== 1) {
            return;
        }

        const selectedTimeGroup = firstSelected.dataset.timegroup;
        const sameTimeGroupCheckboxes = samePartNumberCheckboxes.filter(
            checkbox => checkbox.dataset.timegroup === selectedTimeGroup
        );

        const allTimeGroupSelected = sameTimeGroupCheckboxes.every(checkbox => checkbox.checked);

        if (allTimeGroupSelected) {
            return;
        }

        const timeGroupButton = row.querySelector(".select-time-group");

        if (!timeGroupButton) {
            return;
        }

        const countElement = timeGroupButton.querySelector(".select-time-group-count");

        if (countElement) {
            countElement.textContent = sameTimeGroupCheckboxes.length;
        }

        timeGroupButton.style.display = "inline-flex";
    }

    function hasFilterInputValue() {
        return Array.from(filterInputs).some(input => input.value.trim() !== "");
    }

    function updateFilterButtons() {
        const hasInputValue = hasFilterInputValue();

        if (applyFiltersButton) {
            applyFiltersButton.disabled = !hasInputValue;
        }

        if (clearFiltersButton) {
            clearFiltersButton.disabled = !hasInputValue && !hasAppliedFilters;
        }
    }

    filterInputs.forEach(input => {
        input.addEventListener("input", updateFilterButtons);
        input.addEventListener("change", updateFilterButtons);
    });

    clearFiltersButton?.addEventListener("click", function () {
        if (hasAppliedFilters) {
            if (window.TestFusionLoading) { window.TestFusionLoading.navigate(clearFiltersUrl, "reports", "#test-results-list"); }
            else { window.location.href = clearFiltersUrl; }
            return;
        }

        filterInputs.forEach(input => {
            input.value = "";
        });

        updateFilterButtons();
    });

    function updateSortIndicators() {
        sortButtons.forEach(button => {
            const indicator = button.querySelector(".sort-indicator");

            if (!indicator) {
                return;
            }

            if (button.dataset.sort !== currentSortColumn) {
                indicator.textContent = testResultsList.dataset.symbolSortNeutral;
                return;
            }

            indicator.textContent = currentSortDirection === "asc" ? testResultsList.dataset.symbolSortAscending : testResultsList.dataset.symbolSortDescending;
        });
    }

    function sortRows(column) {
        if (currentSortColumn === column) {
            currentSortDirection = currentSortDirection === "asc" ? "desc" : "asc";
        }
        else {
            currentSortColumn = column;
            currentSortDirection = "asc";
        }

        const rows = Array.from(testResultsList.querySelectorAll(".data-row"));

        rows.sort((a, b) => {
            let comparison = 0;

            if (column === "datetime") {
                comparison = Number(a.dataset.datetime) - Number(b.dataset.datetime);
            }
            else if (column === "partnumber") {
                comparison = Number(a.dataset.partnumberRank) - Number(b.dataset.partnumberRank);
            }
            else {
                const valueA = a.querySelector(`[data-column="${column}"]`)?.textContent ?? a.dataset[column] ?? "";
                const valueB = b.querySelector(`[data-column="${column}"]`)?.textContent ?? b.dataset[column] ?? "";

                comparison = valueA.localeCompare(valueB, undefined, {
                    numeric: true,
                    sensitivity: "base"
                });
            }

            return currentSortDirection === "asc" ? comparison : -comparison;
        });

        rows.forEach(row => {
            testResultsList.appendChild(row);
        });

        if (resetSortButton) {
            resetSortButton.disabled = false;
        }

        updateSortIndicators();
        updateSelection();
    }

    function resetSorting() {
        originalRows.forEach(row => {
            testResultsList.appendChild(row);
        });

        currentSortColumn = null;
        currentSortDirection = "asc";

        if (resetSortButton) {
            resetSortButton.disabled = true;
        }

        updateSortIndicators();
        updateSelection();
    }

    checkboxes.forEach(checkbox => {
        checkbox.addEventListener("change", function () {
            const partNumber = this.dataset.partnumber;

            if (this.checked) {
                const selected = getCheckboxesInCurrentOrder().filter(checkbox => checkbox.checked);
                const differentPartNumber = selected.some(
                    checkbox => checkbox.dataset.partnumber !== partNumber
                );

                if (differentPartNumber) {
                    window.alert(differentPartNumberMessage);
                    this.checked = false;
                }
            }

            updateSelection();
        });
    });

    selectAllSameButtons.forEach(button => {
        button.addEventListener("click", function () {
            const partNumber = this.dataset.partnumber;

            getCheckboxesInCurrentOrder().forEach(checkbox => {
                if (checkbox.dataset.partnumber === partNumber) {
                    checkbox.checked = true;
                }
            });

            updateSelection();
        });
    });

    selectTimeGroupButtons.forEach(button => {
        button.addEventListener("click", function () {
            const partNumber = this.dataset.partnumber;
            const timeGroup = this.dataset.timegroup;

            getCheckboxesInCurrentOrder().forEach(checkbox => {
                if (
                    checkbox.dataset.partnumber === partNumber &&
                    checkbox.dataset.timegroup === timeGroup
                ) {
                    checkbox.checked = true;
                }
            });

            updateSelection();
        });
    });

    filterToggleButton?.addEventListener("click", function () {
        const isOpen = filterPanel?.classList.toggle("is-open") ?? false;

        filterToggleButton.setAttribute("aria-expanded", isOpen.toString());

        if (filterToggleIndicator) {
            filterToggleIndicator.textContent = isOpen ? filterToggleButton.dataset.symbolExpanded : filterToggleButton.dataset.symbolCollapsed;
        }
    });

    sortButtons.forEach(button => {
        button.addEventListener("click", function () {
            sortRows(this.dataset.sort);
        });
    });

    resetSortButton?.addEventListener("click", resetSorting);

    clearSelectedButton?.addEventListener("click", function () {
        getCheckboxesInCurrentOrder().forEach(checkbox => {
            checkbox.checked = false;
        });

        updateSelection();
    });

    updateSelection();
    updateSortIndicators();
    updateFilterButtons();

    if (resetSortButton) {
        resetSortButton.disabled = true;
    }

    window.addEventListener("pageshow", function () {
        updateSelection();
        updateSortIndicators();

        if (resetSortButton) {
            resetSortButton.disabled = currentSortColumn === null;
        }
    });
});
