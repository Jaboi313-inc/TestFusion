(() => {
    const status = document.getElementById("loading-status");
    const statusText = document.getElementById("loading-status-text");
    const elapsedText = document.getElementById("loading-status-elapsed");
    const main = document.querySelector("main[data-page-kind]");
    if (!status || !statusText || !main) { return; }

    let active = null;

    function resolveKind(kind, url) {
        if (kind === "current") { kind = main.dataset.pageKind; }
        if (kind === "route") { kind = new URL(url, location.href).pathname.split("/").filter(Boolean)[0]?.toLowerCase() || "home"; }
        return kind === "home" ? "reports" : kind;
    }

    function bar(width) {
        const element = document.createElement("span");
        element.className = "skeleton-bar";
        element.style.setProperty("--line-width", width + "%");
        return element;
    }

    function tableSkeleton(kind, columns) {
        const table = document.createElement("div");
        table.className = "skeleton-table skeleton-" + kind;
        table.style.setProperty("--loading-columns", columns);
        const cellCount = kind === "reports" || kind === "analysis" ? columns + 1 : columns;
        for (let row = 0; row < 9; row++) {
            const line = document.createElement("div");
            line.className = "skeleton-row";
            for (let column = 0; column < cellCount; column++) {
                const cell = document.createElement("div");
                cell.className = "skeleton-cell";
                cell.append(bar(kind === "reports" && column === 0 && row > 0 ? 12 : 40 + (row * 13 + column * 17) % 46));
                if (kind === "analysis" || (kind === "logs" && column === cellCount - 1)) {
                    cell.append(bar(50 + (row + column * 11) % 40), bar(30 + (row * 7 + column * 13) % 50));
                }
                line.append(cell);
            }
            table.append(line);
        }
        return table;
    }

    function cardSkeleton(kind) {
        const cards = document.createElement("div");
        cards.className = "skeleton-cards";
        for (let i = 0; i < 4; i++) {
            const card = document.createElement("div");
            card.className = "skeleton-card";
            card.append(bar(40), bar(85), bar(48), bar(62), bar(35));
            cards.append(card);
        }
        if (kind !== "settings") { return cards; }
        const layout = document.createElement("div");
        layout.className = "skeleton-settings";
        const sidebar = document.createElement("div");
        sidebar.className = "skeleton-card";
        for (let i = 0; i < 7; i++) { sidebar.append(bar(65 + i % 3 * 10)); }
        layout.append(sidebar, cards);
        return layout;
    }

    function createSkeleton(kind, columns) {
        if (kind === "json") {
            return document.getElementById("json-loading-template")?.content.cloneNode(true) ?? cardSkeleton("debug");
        }
        if (kind === "settings" || kind === "debug") { return cardSkeleton(kind); }
        return tableSkeleton(kind, columns);
    }

    function show(kind, targetSelector, message, requestedColumns, trigger) {
        if (active) { return false; }
        const target = targetSelector ? document.querySelector(targetSelector) : null;
        const loadingKind = ["reports", "analysis", "settings", "debug", "database", "logs", "json"].includes(kind) ? kind : "status";
        const defaultColumns = loadingKind === "reports" ? Number(document.getElementById("test-results-list")?.style.getPropertyValue("--injector-column-count")) || 4
            : loadingKind === "database" ? 7 : loadingKind === "logs" ? 3 : 3;
        const columns = Math.min(20, Math.max(1, Number(requestedColumns) || defaultColumns));
        document.documentElement.style.setProperty("--loading-navbar-height", (document.querySelector("body > header")?.getBoundingClientRect().bottom || 84) + "px");

        let skeleton = null;
        if (loadingKind !== "status") {
            skeleton = document.createElement("div");
            skeleton.setAttribute("aria-hidden", "true");
            skeleton.append(createSkeleton(loadingKind, columns));
            if (target) {
                target.before(skeleton);
                target.setAttribute("data-loading-hidden", "");
            } else {
                skeleton.className = "loading-overlay";
                document.body.append(skeleton);
            }
        }

        active = { skeleton, target, trigger, wasInert: main.inert, previousBusy: main.getAttribute("aria-busy") };
        trigger?.setAttribute("data-loading-busy", "");
        main.inert = true;
        main.setAttribute("aria-busy", "true");
        status.hidden = false;
        statusText.textContent = message || statusText.dataset.defaultMessage;
        return true;
    }

    function reset() {
        if (!active) { return; }
        if (active.elapsedTimer != null) { window.clearInterval(active.elapsedTimer); }
        if (elapsedText) { elapsedText.hidden = true; elapsedText.textContent = ""; }
        active.skeleton?.remove();
        active.target?.removeAttribute("data-loading-hidden");
        active.trigger?.removeAttribute("data-loading-busy");
        main.inert = active.wasInert;
        if (active.previousBusy === null) { main.removeAttribute("aria-busy"); }
        else { main.setAttribute("aria-busy", active.previousBusy); }
        status.hidden = true;
        statusText.textContent = "";
        active = null;
    }

    function trackElapsed(request) {
        if (!elapsedText) { return; }
        const start = performance.now();
        const tick = () => {
            if (active !== request) { return; }
            const totalSeconds = Math.floor((performance.now() - start) / 1000);
            const hours = Math.floor(totalSeconds / 3600);
            const minutes = Math.floor(totalSeconds / 60) % 60;
            const seconds = totalSeconds % 60;
            elapsedText.textContent = (hours ? hours + ":" : "") + String(minutes).padStart(2, "0") + ":" + String(seconds).padStart(2, "0");
        };
        elapsedText.hidden = false;
        tick();
        request.elapsedTimer = window.setInterval(tick, 1000);
    }

    function downloadName(disposition) {
        const encoded = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(disposition)?.[1];
        if (encoded) {
            try { return decodeURIComponent(encoded.trim()); } catch { }
        }
        return /filename\s*=\s*"([^"]+)"/i.exec(disposition)?.[1]
            || /filename\s*=\s*([^;]+)/i.exec(disposition)?.[1].trim() || "download";
    }

    async function download(url, options, errorMessage, trigger, isPdf = false) {
        if (!show("status", null, isPdf ? statusText.dataset.pdfGenerating : null, null, trigger)) { return; }
        const request = active;
        if (isPdf) { trackElapsed(request); }
        try {
            const response = await fetch(url, options);
            if (active !== request) { return; }
            if (window.TestFusionDatabase?.showIfUnavailable(response)) { return; }
            const disposition = response.headers.get("Content-Disposition") || "";
            if (!response.ok || !/attachment/i.test(disposition)) { throw new Error("Download failed"); }
            if (isPdf) { statusText.textContent = statusText.dataset.pdfDownloading; }
            const blob = await response.blob();
            if (active !== request) { return; }
            const fileUrl = URL.createObjectURL(blob);
            const anchor = document.createElement("a");
            anchor.href = fileUrl;
            anchor.download = downloadName(disposition).replace(/[\\/]/g, "_");
            document.body.append(anchor);
            anchor.click();
            anchor.remove();
            window.setTimeout(() => URL.revokeObjectURL(fileUrl), 60000);
        } catch {
            if (active === request) { window.alert(errorMessage); }
        } finally {
            if (active === request) { reset(); }
        }
    }

    document.addEventListener("submit", event => {
        if (event.defaultPrevented || !event.target.matches("form[data-loading], form[data-loading-export]")) { return; }
        const form = event.target;
        if (form.hasAttribute("data-loading-export")) {
            event.preventDefault();
            if (!active) {
                const data = new URLSearchParams(new FormData(form, event.submitter || undefined));
                void download(form.action, { method: "POST", body: data }, form.dataset.loadingExport, event.submitter, form.hasAttribute("data-loading-pdf"));
            }
            return;
        }
        const kind = resolveKind(form.dataset.loading, form.action);
        const selectedCount = kind === "analysis" ? new FormData(form).getAll("selectedIds").length : 0;
        if (!show(kind, form.dataset.loadingTarget, form.dataset.loadingMessage, form.dataset.loadingColumns || selectedCount, event.submitter)) {
            event.preventDefault();
        }
    });

    document.addEventListener("click", event => {
        const link = event.target.closest("a[data-loading][href], a[data-loading-export][href]");
        if (event.defaultPrevented || !link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || link.target || link.hasAttribute("download")) { return; }
        const url = new URL(link.href, location.href);
        if (url.origin !== location.origin) { return; }
        if (link.hasAttribute("data-loading-export")) {
            event.preventDefault();
            if (!active) { void download(url.href, {}, link.dataset.loadingExport, link, link.hasAttribute("data-loading-pdf")); }
            return;
        }
        // An anchor on the current document requires no server request.
        if (url.pathname === location.pathname && url.search === location.search && url.hash) { return; }
        if (!show(resolveKind(link.dataset.loading, url), link.dataset.loadingTarget, link.dataset.loadingMessage, link.dataset.loadingColumns, link)) {
            event.preventDefault();
        }
    });

    window.addEventListener("pageshow", reset);
    window.navigation?.addEventListener("navigateerror", reset);

    window.TestFusionLoading = {
        navigate(url, kind, target) {
            if (show(kind, target)) { location.href = url; }
        }
    };
})();
