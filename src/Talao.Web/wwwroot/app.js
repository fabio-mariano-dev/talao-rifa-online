// Small browser helpers called from Blazor components.
window.talao = {
    // The Clipboard API requires HTTPS; the textarea fallback covers plain-HTTP setups.
    copy: async function (text) {
        try {
            if (navigator.clipboard && window.isSecureContext) {
                await navigator.clipboard.writeText(text);
                return true;
            }
        } catch { /* use fallback */ }

        const area = document.createElement("textarea");
        area.value = text;
        area.setAttribute("readonly", "");
        area.style.position = "fixed";
        area.style.opacity = "0";
        document.body.appendChild(area);
        area.select();
        let ok = false;
        try { ok = document.execCommand("copy"); } catch { ok = false; }
        document.body.removeChild(area);
        return ok;
    }
};

// Escape closes the topmost dialog through its own close button.
document.addEventListener("keydown", function (event) {
    if (event.key !== "Escape") return;
    const buttons = document.querySelectorAll(".modal-backdrop .modal-header .icon-button");
    if (buttons.length) buttons[buttons.length - 1].click();
});
