document.addEventListener("click", function (event) {
    const confirmElement = event.target.closest("[data-confirm]:not(form)");

    if (confirmElement) {
        const message = confirmElement.dataset.confirm;

        if (message && !window.confirm(message)) {
            event.preventDefault();
            return;
        }
    }

    const smoothScrollLink = event.target.closest('a[data-smooth-scroll][href^="#"]');

    if (!smoothScrollLink) {
        return;
    }

    const href = smoothScrollLink.getAttribute("href");

    if (!href || href === "#") {
        return;
    }

    const target = document.querySelector(href);

    if (!target) {
        return;
    }

    event.preventDefault();

    target.scrollIntoView({
        behavior: "smooth",
        block: "start"
    });
});

document.addEventListener("submit", function (event) {
    const form = event.target.closest("form[data-confirm]");

    if (!form) {
        return;
    }

    const message = form.dataset.confirm;

    if (message && !window.confirm(message)) {
        event.preventDefault();
    }
});

document.addEventListener("change", event => {
    if (event.target.matches("[data-submit-on-change]")) { event.target.form?.requestSubmit(); }
});

function validateRuntimeRanges(form) {
    let valid = true;
    form.querySelectorAll("[data-duration-field]").forEach(field => {
        const input = field.querySelector("[data-duration-value]");
        const unit = field.querySelector("[data-duration-unit]");
        const storage = field.querySelector("[data-duration-storage]");
        let isValid = input.matches(":disabled");

        if (!isValid) {
            const factor = Number(unit.value);
            const maximum = Number(field.dataset.maximum);
            const value = input.valueAsNumber;
            const converted = value * factor;
            if (Number.isSafeInteger(factor) && factor > 0) {
                input.max = String(Math.floor(maximum / factor));
            }
            isValid = input.validity.valid && Number.isSafeInteger(value) &&
                Number.isSafeInteger(converted) && converted >= 1 && converted <= maximum &&
                Number.isSafeInteger(factor) && factor > 0;
            storage.value = isValid ? String(converted) : "";
        }

        updateRuntimeFieldValidation(input, field.querySelector("[data-runtime-error]"), field.dataset.invalidMessage, isValid);
        valid = valid && isValid;
    });

    form.querySelectorAll("[data-runtime-range]").forEach(input => {
        const isValid = input.matches(":disabled") || input.validity.valid;
        updateRuntimeFieldValidation(input, input.parentElement.querySelector("[data-runtime-error]"), input.dataset.invalidMessage, isValid);
        valid = valid && isValid;
    });
    return valid;
}

function updateRuntimeFieldValidation(input, error, message, isValid) {
    if (error) {
        error.textContent = isValid ? "" : message;
        error.classList.toggle("field-validation-error", !isValid);
        error.classList.toggle("field-validation-valid", isValid);
    }
    input.setAttribute("aria-invalid", String(!isValid));
}


window.TestFusionDatabase = {
    show(scroll = true) {
        const banner = document.getElementById("database-connection-error");
        if (!banner) { return false; }
        banner.hidden = false;
        if (scroll) { banner.scrollIntoView({ block: "nearest" }); }
        return true;
    },
    showIfUnavailable(response) {
        if (response.status !== 503 || response.headers.get("X-TestFusion-Database-Unavailable") !== "1") { return false; }
        return this.show();
    }
};

document.addEventListener("DOMContentLoaded", () => {
    const banner = document.getElementById("database-connection-error");
    const retry = banner?.querySelector("button");
    retry?.addEventListener("click", async () => {
        retry.disabled = true;
        try {
            const response = await fetch(banner.dataset.checkUrl, { cache: "no-store", signal: AbortSignal.timeout(10000) });
            if (response.status === 204) { banner.hidden = true; }
        } catch { }
        finally { retry.disabled = false; }
    });
});
