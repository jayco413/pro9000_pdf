// Talks to the PDF Pro 9000 native messaging host. The browser API is passed in so tests can stand in for it.

/** The host name registered by the PDF Pro 9000 installer. */
export const HOST_NAME = "com.pdfpro9000.open";

export const NOT_INSTALLED =
    "PDF Pro 9000 isn't installed on this computer, or its connection to the browser is missing. " +
    "Install or repair PDF Pro 9000, then try again.";

export const STOPPED = "PDF Pro 9000 stopped before it could open the PDF. Try again.";

/** True when the browser couldn't find or start the host at all, rather than the host stopping part way. */
export function isMissingHost(reason) {
    return !reason || /not found|forbidden|failed to start|no such native application/i.test(reason);
}

/**
 * Makes a client. connectNative is runtime.connectNative; lastError returns the browser's reason a port closed
 * (Chrome puts it in runtime.lastError, Firefox on the port).
 */
export function makeHostClient(connectNative, lastError) {
    return {
        /** Sends the messages in order and resolves with the host's one reply, or rejects with a message to show. */
        send(messages) {
            return new Promise((resolve, reject) => {
                let settled = false;
                const port = connectNative(HOST_NAME);
                port.onMessage.addListener((reply) => {
                    settled = true;
                    port.disconnect();
                    if (reply && reply.ok) {
                        resolve(reply);
                    } else {
                        reject(new Error(reply && reply.error ? reply.error : "PDF Pro 9000 couldn't open the PDF."));
                    }
                });
                port.onDisconnect.addListener((closed) => {
                    if (!settled) {
                        settled = true;
                        const reason = lastError(closed);
                        reject(new Error(isMissingHost(reason) ? NOT_INSTALLED : STOPPED));
                    }
                });
                for (const message of messages) {
                    port.postMessage(message);
                }
            });
        },
    };
}
