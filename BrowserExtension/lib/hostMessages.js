// Pure builders for the messages the native messaging host understands (see BrowserHostSession in the app).

/** Bytes of PDF per "chunk" message; as Base64 that is 4 MiB, well under every browser's message limit. */
export const CHUNK_BYTES = 3 * 1024 * 1024;

/** Characters converted at a time, so String.fromCharCode never gets too many arguments. */
const CONVERT_BLOCK = 0x8000;

/** Asks the app to open a file that is already on this computer. */
export function openFileMessage(url) {
    return { type: "open-file", url };
}

/** The messages that send a downloaded PDF: begin, one chunk per CHUNK_BYTES, end. */
export function transferMessages(name, bytes, btoaFn, chunkBytes = CHUNK_BYTES) {
    const messages = [{ type: "begin", name, size: bytes.length }];
    for (let start = 0; start < bytes.length; start += chunkBytes) {
        messages.push({ type: "chunk", data: toBase64(bytes.subarray(start, start + chunkBytes), btoaFn) });
    }

    messages.push({ type: "end" });
    return messages;
}

/** Base64 of a byte array, through the binary string btoa expects. */
export function toBase64(bytes, btoaFn) {
    let binary = "";
    for (let start = 0; start < bytes.length; start += CONVERT_BLOCK) {
        binary += String.fromCharCode.apply(null, bytes.subarray(start, start + CONVERT_BLOCK));
    }

    return btoaFn(binary);
}
