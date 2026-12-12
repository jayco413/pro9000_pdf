// Pure helpers for deciding what a URL is and what to call the PDF behind it.

/** True for a file on this computer, which the app opens directly. */
export function isFileUrl(url) {
    return typeof url === "string" && url.toLowerCase().startsWith("file:");
}

/** True for a web address the extension can download with the person's own browser session. */
export function isWebUrl(url) {
    return typeof url === "string" && /^https?:/i.test(url);
}

/**
 * The file name for a downloaded PDF: the server's Content-Disposition name when it gives one, otherwise the last
 * part of the address. The app makes the name safe, so this only has to pick the best one.
 */
export function fileNameFor(url, contentDisposition) {
    const fromHeader = nameFromContentDisposition(contentDisposition);
    if (fromHeader) {
        return fromHeader;
    }

    try {
        const segments = new URL(url).pathname.split("/").filter((s) => s.length > 0);
        const last = segments.length > 0 ? decodeURIComponent(segments[segments.length - 1]) : "";
        return last || "document.pdf";
    } catch {
        return "document.pdf";
    }
}

/** Reads filename*=UTF-8''... (preferred, as it carries non-ASCII names) or filename="...". */
export function nameFromContentDisposition(header) {
    if (typeof header !== "string") {
        return null;
    }

    const extended = /filename\*\s*=\s*([^']*)'[^']*'([^;]+)/i.exec(header);
    if (extended) {
        try {
            return decodeURIComponent(extended[2].trim().replace(/^"|"$/g, ""));
        } catch {
            // Badly encoded; fall back to the plain name.
        }
    }

    const plain = /filename\s*=\s*("([^"]*)"|[^;]+)/i.exec(header);
    if (plain) {
        const name = (plain[2] ?? plain[1]).trim();
        return name.length > 0 ? name : null;
    }

    return null;
}
