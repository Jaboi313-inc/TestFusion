document.addEventListener("DOMContentLoaded", function () {
    const form = document.querySelector(".settings-form");
    const saveButton = document.getElementById("settings-save");
    const navigationLinks = Array.from(document.querySelectorAll(".settings-navigation a"));
    const sections = Array.from(document.querySelectorAll(".settings-section"));
    const message = document.querySelector(".settings-message-temporary");

    let isNavigationScrolling = false;
    let navigationScrollTimeout = null;
    let clickedSectionId = null;

    if (form && saveButton) {
        const getFormState = () => new URLSearchParams(new FormData(form)).toString();
        const initialState = getFormState();

        function updateSaveButton() {
            saveButton.disabled = getFormState() === initialState;
        }

        form.addEventListener("input", updateSaveButton);
        form.addEventListener("change", updateSaveButton);
    }

    if (message) {
        const closeButton = message.querySelector(".settings-message-close");
        const duration = parseInt(message.dataset.duration || "5000", 10);
        let hideTimeout;

        message.style.setProperty("--message-duration", duration + "ms");

        function hideMessage() {
            window.clearTimeout(hideTimeout);
            message.classList.add("is-hiding");

            window.setTimeout(function () {
                message.remove();
            }, 300);
        }

        requestAnimationFrame(function () {
            message.classList.add("is-counting");
        });

        hideTimeout = window.setTimeout(hideMessage, duration);

        if (closeButton) {
            closeButton.addEventListener("click", hideMessage);
        }
    }

    function getNavbarHeight() {
        const value = getComputedStyle(document.documentElement).getPropertyValue("--navbar-height");
        const height = parseFloat(value);
        return Number.isNaN(height) ? 70 : height;
    }

    function setActiveNavigation(sectionId) {
        navigationLinks.forEach(function (link) {
            link.classList.toggle("active", link.getAttribute("href") === "#" + sectionId);
        });
    }

    function getCurrentSection() {
        const activationLine = getNavbarHeight() + 40;
        let activeSection = sections[0];

        sections.forEach(function (section) {
            if (section.getBoundingClientRect().top <= activationLine) {
                activeSection = section;
            }
        });

        const scrollBottom = window.scrollY + window.innerHeight;
        const pageBottom = document.documentElement.scrollHeight;

        if (scrollBottom >= pageBottom - 5) {
            activeSection = sections[sections.length - 1];
        }

        return activeSection;
    }

    function updateActiveNavigation() {
        if (sections.length === 0) {
            return;
        }

        if (isNavigationScrolling) {
            if (clickedSectionId) {
                setActiveNavigation(clickedSectionId);
            }

            window.clearTimeout(navigationScrollTimeout);
            navigationScrollTimeout = window.setTimeout(function () {
                isNavigationScrolling = false;

                if (clickedSectionId) {
                    setActiveNavigation(clickedSectionId);
                }
            }, 150);

            return;
        }

        const activeSection = getCurrentSection();

        if (activeSection) {
            setActiveNavigation(activeSection.id);
        }
    }

    navigationLinks.forEach(function (link) {
        link.addEventListener("click", function (event) {
            event.preventDefault();

            const href = link.getAttribute("href");

            if (!href) {
                return;
            }

            const section = document.getElementById(href.substring(1));

            if (!section) {
                return;
            }

            clickedSectionId = section.id;
            isNavigationScrolling = true;
            window.clearTimeout(navigationScrollTimeout);
            setActiveNavigation(clickedSectionId);

            section.scrollIntoView({
                behavior: "smooth",
                block: "start"
            });
        });
    });

    window.addEventListener("scroll", updateActiveNavigation, { passive: true });
    window.addEventListener("resize", function () {
        if (!isNavigationScrolling) {
            updateActiveNavigation();
        }
    });

    updateActiveNavigation();


    const rulesBody = document.getElementById("result-limit-rules");
    const ruleTemplate = document.getElementById("result-limit-rule-template");
    const addRuleButton = document.getElementById("result-limit-add-rule");
    const previewRows = document.getElementById("result-limit-preview-rows");
    const previewContainer = document.getElementById("result-limit-preview");
    const maxOptionsInput = document.getElementById("ResultLimitSettings_MaxOptions");

    if (rulesBody && ruleTemplate && addRuleButton && previewRows && previewContainer && maxOptionsInput) {
        function getRules() {
            return Array.from(rulesBody.querySelectorAll(".result-limit-rule")).map(function (row) {
                return {
                    fromTotal: Number(row.querySelector('[name$=".FromTotal"]')?.value),
                    step: Number(row.querySelector('[name$=".Step"]')?.value)
                };
            });
        }

        function isPositiveInteger(value) { return Number.isSafeInteger(value) && value >= 1; }

        function createOptions(total, config) {
            if (total <= 0) { return []; }

            const rule = config.rules.filter(x => x.fromTotal <= total).sort((a, b) => b.fromTotal - a.fromTotal)[0];
            const fixed = [25, 50, 100].filter(x => x < total);

            const lastIndex = rule.step < total ? Math.floor((total - 1 - rule.step) / rule.step) : -1;
            const last = lastIndex >= 0 ? rule.step + lastIndex * rule.step : -1;
            const first = Math.min(...fixed, last >= 0 ? rule.step : Infinity);
            const maximum = Math.max(...fixed, last);
            if (!Number.isFinite(first)) { return []; }

            const cap = config.maxOptions - 1;
            const selected = new Set();
            if (selected.size < cap) { selected.add(first); }
            if (selected.size < cap) { selected.add(maximum); }

            function nearest(target, lower, upper) {
                const candidates = fixed.filter(x => x > lower && x < upper);
                if (lastIndex >= 0) {
                    const index = Math.floor((target - rule.step) / rule.step);
                    for (let offset = -1; offset <= 2; offset++) {
                        const i = index + offset;
                        if (i < 0 || i > lastIndex) { continue; }
                        const value = rule.step + i * rule.step;
                        if (value > lower && value < upper) { candidates.push(value); }
                    }
                }
                if (candidates.length === 0) { return 0; }
                return candidates.reduce((best, x) =>
                    Math.abs(Math.log(x / target)) < Math.abs(Math.log(best / target)) ? x : best);
            }

            while (selected.size < cap) {
                const values = [...selected].sort((a, b) => a - b);
                let bestGap = -1;
                let bestCandidate = 0;
                for (let i = 0; i < values.length - 1; i++) {
                    const lower = values[i];
                    const upper = values[i + 1];
                    const candidate = nearest(Math.sqrt(lower * upper), lower, upper);
                    const gap = Math.log(upper / lower);
                    if (candidate !== 0 && gap > bestGap) {
                        bestGap = gap;
                        bestCandidate = candidate;
                    }
                }
                if (bestCandidate === 0) { break; }
                selected.add(bestCandidate);
            }
            return [...selected].sort((a, b) => a - b);
        }

        function updatePreview() {
            const config = {
                maxOptions: Number(maxOptionsInput.value),
                rules: getRules()
            };
            const valid = Number.isSafeInteger(config.maxOptions) && config.maxOptions >= 2 && config.maxOptions <= 10 &&
                config.rules.length >= 1 && config.rules.length <= 20 &&
                config.rules.some(x => x.fromTotal === 0) &&
                config.rules.every(x => Number.isSafeInteger(x.fromTotal) && x.fromTotal >= 0 && isPositiveInteger(x.step)) &&
                new Set(config.rules.map(x => x.fromTotal)).size === config.rules.length;

            previewRows.replaceChildren();
            if (!valid) {
                const row = previewRows.insertRow();
                const cell = row.insertCell();
                cell.colSpan = 2;
                cell.textContent = previewContainer.dataset.invalidMessage || "Invalid configuration";
                cell.className = "settings-field-error";
                return;
            }

            const formatter = new Intl.NumberFormat(document.documentElement.lang || "nl-NL");
            const allLabel = previewContainer.dataset.allLabel || "All";
            const currentTotal = Math.max(0, Math.floor(Number(previewContainer.dataset.currentTotal) || 0));
            const totals = [currentTotal, ...[90, 180, 260, 1001, 10000].filter(value => value !== currentTotal)];

            totals.forEach(function (total, index) {
                const row = previewRows.insertRow();
                const totalCell = row.insertCell();
                const dropdownCell = row.insertCell();
                totalCell.textContent = formatter.format(total);

                if (index === 0) {
                    row.classList.add("settings-result-limit-current-row");
                    const label = document.createElement("span");
                    label.className = "settings-result-limit-current-label";
                    label.textContent = previewContainer.dataset.currentLabel || "Current";
                    totalCell.append(" ", label);
                }

                const choices = createOptions(total, config).map(value => formatter.format(value));
                choices.push(`${allLabel} (${formatter.format(total)})`);
                dropdownCell.textContent = choices.join(", ");
            });
        }

        function readFrom(row) { return Number(row.querySelector('[name$=".FromTotal"]')?.value || 0); }
        function writeFrom(row, value) { row.querySelector('[name$=".FromTotal"]').value = String(value); }
        function readStep(row) { return Math.max(1, Number(row.querySelector('[name$=".Step"]')?.value || 1)); }

        function reindexRules() {
            rulesBody.querySelectorAll(".result-limit-rule").forEach(function (row, index) {
                row.querySelectorAll("input").forEach(function (input) {
                    input.name = input.name.replace(/ResultLimitSettings\.Rules\[(?:\d+|__INDEX__)\]/, `ResultLimitSettings.Rules[${index}]`);
                    input.id = input.name.replaceAll(".", "_").replaceAll("[", "_").replaceAll("]", "_");
                });
            });
            const rowCount = rulesBody.querySelectorAll(".result-limit-rule").length;
            addRuleButton.disabled = rowCount >= 20;
            rulesBody.querySelectorAll(".settings-result-limit-insert").forEach(button => { button.disabled = rowCount >= 20; });
            rulesBody.querySelectorAll(".settings-result-limit-remove, .settings-result-limit-drag").forEach(button => { button.disabled = rowCount <= 1; });
        }

        function notifyChanged() {
            form?.dispatchEvent(new Event("input", { bubbles: true }));
            updatePreview();
        }

        function fixAscendingFromValues() {
            const rows = Array.from(rulesBody.querySelectorAll(".result-limit-rule"));
            if (rows.length === 0) { return; }
            writeFrom(rows[0], 0);
            for (let i = 1; i < rows.length; i++) {
                const minimum = readFrom(rows[i - 1]) + 1;
                if (readFrom(rows[i]) < minimum) { writeFrom(rows[i], minimum); }
            }
        }

        function insertRuleAfter(anchor) {
            if (!anchor || rulesBody.querySelectorAll(".result-limit-rule").length >= 20) { return; }
            const next = anchor.nextElementSibling;
            const previousFrom = readFrom(anchor);
            const nextFrom = next ? readFrom(next) : null;
            const newFrom = nextFrom !== null && nextFrom > previousFrom + 1
                ? Math.floor((previousFrom + nextFrom) / 2)
                : previousFrom + (next ? 1 : readStep(anchor));
            const row = ruleTemplate.content.querySelector(".result-limit-rule")?.cloneNode(true);
            if (!row) { return; }
            writeFrom(row, newFrom);
            row.querySelector('[name$=".Step"]').value = anchor.querySelector('[name$=".Step"]').value;
            rulesBody.insertBefore(row, next);
            fixAscendingFromValues();
            reindexRules();
            notifyChanged();
            row.querySelector('[name$=".FromTotal"]')?.focus();
        }

        function finishReorder(row) {
            const rows = Array.from(rulesBody.querySelectorAll(".result-limit-rule"));
            const index = rows.indexOf(row);
            if (index < 0) { return; }
            if (index === 0) {
                writeFrom(row, 0);
            }
            else {
                if (readFrom(rows[0]) !== 0) { writeFrom(rows[0], 0); }
                const previousFrom = readFrom(rows[index - 1]);
                const next = rows[index + 1];
                const nextFrom = next ? readFrom(next) : null;
                const newFrom = nextFrom !== null && nextFrom > previousFrom + 1
                    ? Math.floor((previousFrom + nextFrom) / 2)
                    : next ? previousFrom + 1 : Math.max(readFrom(row), previousFrom + 1);
                writeFrom(row, newFrom);
            }
            fixAscendingFromValues();
            reindexRules();
            notifyChanged();
        }

        function moveRowByKeyboard(row, direction) {
            const sibling = direction < 0 ? row.previousElementSibling : row.nextElementSibling;
            if (!sibling) { return; }
            if (direction < 0) { rulesBody.insertBefore(row, sibling); }
            else { rulesBody.insertBefore(row, sibling.nextElementSibling); }
            finishReorder(row);
            row.querySelector(".settings-result-limit-drag")?.focus();
        }

        addRuleButton.addEventListener("click", function () {
            insertRuleAfter(rulesBody.lastElementChild);
        });

        rulesBody.addEventListener("click", function (event) {
            const button = event.target.closest("button");
            if (!button) { return; }
            if (button.classList.contains("settings-result-limit-insert")) {
                insertRuleAfter(button.closest(".result-limit-rule"));
            }
            if (button.classList.contains("settings-result-limit-remove")) {
                if (rulesBody.querySelectorAll(".result-limit-rule").length <= 1) { return; }
                button.closest(".result-limit-rule")?.remove();
                fixAscendingFromValues();
                reindexRules();
                notifyChanged();
            }
        });

        rulesBody.addEventListener("keydown", function (event) {
            if (!event.target.closest(".settings-result-limit-drag")) { return; }
            if (event.key !== "ArrowUp" && event.key !== "ArrowDown") { return; }
            event.preventDefault();
            moveRowByKeyboard(event.target.closest(".result-limit-rule"), event.key === "ArrowUp" ? -1 : 1);
        });

        let draggedRow = null;
        let dropTarget = null;
        let dropAfter = false;

        function clearDragState() {
            rulesBody.querySelectorAll(".is-dragging, .is-drop-before, .is-drop-after").forEach(row => {
                row.classList.remove("is-dragging", "is-drop-before", "is-drop-after");
            });
            draggedRow = null;
            dropTarget = null;
            dropAfter = false;
        }

        rulesBody.addEventListener("dragstart", function (event) {
            if (!event.target.closest(".settings-result-limit-drag")) { event.preventDefault(); return; }
            draggedRow = event.target.closest(".result-limit-rule");
            event.dataTransfer.effectAllowed = "move";
            event.dataTransfer.setData("text/plain", "result-limit-rule");
            draggedRow.classList.add("is-dragging");
        });

        rulesBody.addEventListener("dragover", function (event) {
            if (!draggedRow) { return; }
            event.preventDefault();
            event.dataTransfer.dropEffect = "move";
            const target = event.target.closest(".result-limit-rule");
            rulesBody.querySelectorAll(".is-drop-before, .is-drop-after").forEach(row => row.classList.remove("is-drop-before", "is-drop-after"));
            dropTarget = target && target !== draggedRow ? target : null;
            if (!dropTarget) { return; }
            const bounds = dropTarget.getBoundingClientRect();
            dropAfter = event.clientY >= bounds.top + bounds.height / 2;
            dropTarget.classList.add(dropAfter ? "is-drop-after" : "is-drop-before");
        });

        rulesBody.addEventListener("drop", function (event) {
            if (!draggedRow) { return; }
            event.preventDefault();
            if (dropTarget) {
                const next = dropAfter ? dropTarget.nextElementSibling : dropTarget;
                const originalNext = draggedRow.nextElementSibling;
                if (next !== draggedRow && next !== originalNext) {
                    rulesBody.insertBefore(draggedRow, next);
                    finishReorder(draggedRow);
                }
            }
            clearDragState();
        });

        rulesBody.addEventListener("dragend", clearDragState);

        rulesBody.addEventListener("input", updatePreview);
        rulesBody.addEventListener("change", function (event) {
            if (!event.target.matches('[name$=".FromTotal"]')) { return; }
            const sortedRows = Array.from(rulesBody.querySelectorAll(".result-limit-rule"))
                .sort((a, b) => readFrom(a) - readFrom(b));
            sortedRows.forEach(row => rulesBody.appendChild(row));
            reindexRules();
            notifyChanged();
        });
        maxOptionsInput.addEventListener("input", updatePreview);
        reindexRules();
        updatePreview();
    }
});