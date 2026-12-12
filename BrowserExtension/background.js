// The extension's controller: connects menus, the toolbar button and notifications to the opener. Logic lives in lib/.
import { makeHostClient } from "./lib/hostClient.js";
import { makeOpener } from "./lib/opener.js";

const api = globalThis.browser ?? globalThis.chrome;

const host = makeHostClient(
    (name) => api.runtime.connectNative(name),
    (port) => port?.error?.message ?? api.runtime.lastError?.message ?? null);

const opener = makeOpener({ fetchFn: (url, init) => fetch(url, init), host, btoaFn: (s) => btoa(s) });

const LINK_MENU = "open-link";
const PAGE_MENU = "open-page";

api.runtime.onInstalled.addListener(() => {
    api.contextMenus.create({ id: LINK_MENU, title: "Open link in PDF Pro 9000", contexts: ["link"] });
    api.contextMenus.create({ id: PAGE_MENU, title: "Open in PDF Pro 9000", contexts: ["page", "frame"] });
});

api.contextMenus.onClicked.addListener((info, tab) => {
    const fromLink = info.menuItemId === LINK_MENU;
    const url = fromLink ? info.linkUrl : info.frameUrl ?? info.pageUrl ?? tab?.url;
    openAndReport(url, fromLink);
});

api.action.onClicked.addListener((tab) => openAndReport(tab?.url));

async function openAndReport(url, fromLink = false) {
    try {
        await opener.open(url, { fromLink });
    } catch (error) {
        api.notifications.create({
            type: "basic",
            iconUrl: api.runtime.getURL("icons/icon-128.png"),
            title: "PDF Pro 9000",
            message: error instanceof Error ? error.message : String(error),
        });
    }
}
