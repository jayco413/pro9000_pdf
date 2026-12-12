import { test } from "node:test";
import assert from "node:assert/strict";
import { openFileMessage, toBase64, transferMessages } from "../lib/hostMessages.js";

test("a PDF is sent as begin, chunks and end, and the chunks rebuild the bytes", () => {
    const bytes = new Uint8Array(25).map((_, i) => i * 7);

    const messages = transferMessages("a.pdf", bytes, btoa, 10);

    assert.deepEqual(messages[0], { type: "begin", name: "a.pdf", size: 25 });
    assert.deepEqual(messages.at(-1), { type: "end" });
    const chunks = messages.slice(1, -1);
    assert.equal(chunks.length, 3);
    const rebuilt = Buffer.concat(chunks.map((c) => Buffer.from(c.data, "base64")));
    assert.deepEqual(new Uint8Array(rebuilt), bytes);
});

test("an empty download still begins and ends, so the app can refuse it", () => {
    assert.deepEqual(transferMessages("a.pdf", new Uint8Array(0), btoa).map((m) => m.type), ["begin", "end"]);
});

test("large arrays convert to Base64 without overflowing the argument limit", () => {
    const bytes = new Uint8Array(200_000).map((_, i) => i % 256);
    assert.equal(toBase64(bytes, btoa), Buffer.from(bytes).toString("base64"));
});

test("local files are named by their file address", () => {
    assert.deepEqual(openFileMessage("file:///C:/a.pdf"), { type: "open-file", url: "file:///C:/a.pdf" });
});
