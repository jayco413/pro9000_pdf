// A stand-in for a native messaging port: records what is posted and replies with a scripted answer.

export function makeFakeConnect({ reply, disconnectReason } = {}) {
    const calls = { names: [], posted: [], disconnected: 0 };
    const connect = (name) => {
        calls.names.push(name);
        const messageListeners = [];
        const disconnectListeners = [];
        const port = {
            error: null,
            onMessage: { addListener: (f) => messageListeners.push(f) },
            onDisconnect: { addListener: (f) => disconnectListeners.push(f) },
            postMessage(message) {
                calls.posted.push(message);
                if (message.type === "end" || message.type === "open-file") {
                    queueMicrotask(() => {
                        if (reply) {
                            messageListeners.forEach((f) => f(reply));
                        } else {
                            port.error = disconnectReason ? { message: disconnectReason } : null;
                            disconnectListeners.forEach((f) => f(port));
                        }
                    });
                }
            },
            disconnect() {
                calls.disconnected++;
            },
        };
        return port;
    };
    return { connect, calls };
}
