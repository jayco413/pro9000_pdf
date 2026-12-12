import { test } from "node:test";
import assert from "node:assert/strict";
import { HOST_NAME, NOT_INSTALLED, STOPPED, makeHostClient } from "../lib/hostClient.js";
import { DOWNLOAD_FAILED, FILE_LINK, UNSUPPORTED, makeOpener } from "../lib/opener.js";
import { makeFakeConnect } from "./fakePort.js";

const pdf = new TextEncoder().encode("%PDF-1.7\n%%EOF\n");

function response({ ok = true, status = 200, body = pdf, url = "", disposition = null } = {}) {
    return {
        ok,
        status,
        url,
        headers: { get: (name) => (name === "content-disposition" ? disposition : null) },
        arrayBuffer: async () => body.buffer.slice(body.byteOffset, body.byteOffset + body.byteLength),
    };
}

function setup({ reply = { ok: true }, disconnectReason, fetchFn } = {}) {
    const fake = makeFakeConnect({ reply, disconnectReason });
    const host = makeHostClient(fake.connect, (port) => port?.error?.message ?? null);
    const fetches = [];
    const opener = makeOpener({
        fetchFn: fetchFn ?? (async (url, init) => { fetches.push({ url, init }); return response({ disposition: 'inline; filename="Lease.pdf"' }); }),
        host,
        btoaFn: btoa,
    });
    return { opener, calls: fake.calls, fetches };
}

test("a web PDF is downloaded with the person's cookies and sent to the app", async () => {
    const { opener, calls, fetches } = setup();

    await opener.open("https://example.com/download?id=7");

    assert.deepEqual(fetches, [{ url: "https://example.com/download?id=7", init: { credentials: "include" } }]);
    assert.deepEqual(calls.names, [HOST_NAME]);
    assert.deepEqual(calls.posted.map((m) => m.type), ["begin", "chunk", "end"]);
    assert.equal(calls.posted[0].name, "Lease.pdf");
    assert.equal(Buffer.from(calls.posted[1].data, "base64").toString(), "%PDF-1.7\n%%EOF\n");
    assert.equal(calls.disconnected, 1);
});

test("a local file is handed over by address, without downloading", async () => {
    const { opener, calls, fetches } = setup();

    await opener.open("file:///C:/Docs/a.pdf");

    assert.equal(fetches.length, 0);
    assert.deepEqual(calls.posted, [{ type: "open-file", url: "file:///C:/Docs/a.pdf" }]);
});

test("a file: link on a page is refused, so pages can't reach this computer's or a network's files", async () => {
    const { opener, calls, fetches } = setup();

    await assert.rejects(opener.open("file://attacker.example/share/x.pdf", { fromLink: true }), { message: FILE_LINK });

    assert.equal(calls.names.length, 0);
    assert.equal(fetches.length, 0);
});

test("pages that aren't web or file addresses are refused before anything is sent", async () => {
    const { opener, calls } = setup();
    await assert.rejects(opener.open("chrome://newtab/"), { message: UNSUPPORTED });
    await assert.rejects(opener.open(undefined), { message: UNSUPPORTED });
    assert.equal(calls.names.length, 0);
});

test("download problems come back as plain messages", async () => {
    const offline = setup({ fetchFn: async () => { throw new TypeError("Failed to fetch"); } });
    await assert.rejects(offline.opener.open("https://example.com/a.pdf"), { message: DOWNLOAD_FAILED });

    const refused = setup({ fetchFn: async () => response({ ok: false, status: 403 }) });
    await assert.rejects(refused.opener.open("https://example.com/a.pdf"), { message: "The site refused to send the PDF (error 403)." });
    assert.equal(refused.calls.names.length, 0);
});

test("the app's own refusal is shown as it gave it", async () => {
    const { opener } = setup({ reply: { ok: false, error: "That isn't a PDF file." } });
    await assert.rejects(opener.open("https://example.com/a.pdf"), { message: "That isn't a PDF file." });
});

test("a missing host says to install the app; a host that stops says to try again", async () => {
    const missing = setup({ reply: null, disconnectReason: "Specified native messaging host not found." });
    await assert.rejects(missing.opener.open("https://example.com/a.pdf"), { message: NOT_INSTALLED });

    const firefoxMissing = setup({ reply: null, disconnectReason: "No such native application com.pdfpro9000.open" });
    await assert.rejects(firefoxMissing.opener.open("https://example.com/a.pdf"), { message: NOT_INSTALLED });

    const stopped = setup({ reply: null, disconnectReason: "Native host has exited." });
    await assert.rejects(stopped.opener.open("https://example.com/a.pdf"), { message: STOPPED });
});
