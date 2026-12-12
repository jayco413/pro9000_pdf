// Opens a tab's PDF or a linked PDF in PDF Pro 9000. Network and host access are passed in for testing.
import { fileNameFor, isFileUrl, isWebUrl } from "./pdfLinks.js";
import { openFileMessage, transferMessages } from "./hostMessages.js";

export const UNSUPPORTED =
    "This page can't be opened in PDF Pro 9000. Open a PDF in the tab, or right-click a link to a PDF.";

export const FILE_LINK =
    "Links to files on this computer can't be opened from a web page. Open the file from PDF Pro 9000 instead.";

export const DOWNLOAD_FAILED = "The PDF couldn't be downloaded. Check your connection and try again.";

/**
 * Makes an opener. fetchFn downloads with the person's own cookies, so PDFs behind a sign-in work; host is a client
 * from makeHostClient; btoaFn is the browser's btoa.
 */
export function makeOpener({ fetchFn, host, btoaFn }) {
    return {
        /**
         * Opens url in the app. fromLink is true for a link on a page: web pages can't normally reach files, so a
         * file: link (which may point at another computer's share) is refused, and only the tab's own file opens.
         */
        async open(url, { fromLink = false } = {}) {
            if (isFileUrl(url) && fromLink) {
                throw new Error(FILE_LINK);
            }

            if (isFileUrl(url)) {
                await host.send([openFileMessage(url)]);
                return;
            }

            if (!isWebUrl(url)) {
                throw new Error(UNSUPPORTED);
            }

            let response;
            try {
                response = await fetchFn(url, { credentials: "include" });
            } catch {
                throw new Error(DOWNLOAD_FAILED);
            }

            if (!response.ok) {
                throw new Error(`The site refused to send the PDF (error ${response.status}).`);
            }

            const bytes = new Uint8Array(await response.arrayBuffer());
            const name = fileNameFor(response.url || url, response.headers.get("content-disposition"));
            await host.send(transferMessages(name, bytes, btoaFn));
        },
    };
}
