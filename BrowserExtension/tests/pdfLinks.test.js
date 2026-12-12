import { test } from "node:test";
import assert from "node:assert/strict";
import { fileNameFor, isFileUrl, isWebUrl, nameFromContentDisposition } from "../lib/pdfLinks.js";

test("file and web addresses are told apart", () => {
    assert.equal(isFileUrl("file:///C:/Docs/a.pdf"), true);
    assert.equal(isFileUrl("https://example.com/a.pdf"), false);
    assert.equal(isWebUrl("https://example.com/a.pdf"), true);
    assert.equal(isWebUrl("HTTP://example.com/a.pdf"), true);
    assert.equal(isWebUrl("chrome://extensions"), false);
    assert.equal(isWebUrl(undefined), false);
});

test("the server's name wins, with the UTF-8 form preferred", () => {
    assert.equal(nameFromContentDisposition('attachment; filename="Lease 2026.pdf"'), "Lease 2026.pdf");
    assert.equal(nameFromContentDisposition("inline; filename=plain.pdf"), "plain.pdf");
    assert.equal(
        nameFromContentDisposition("attachment; filename=\"fallback.pdf\"; filename*=UTF-8''%C3%89t%C3%A9.pdf"),
        "Été.pdf");
    assert.equal(nameFromContentDisposition("inline"), null);
    assert.equal(nameFromContentDisposition(null), null);
});

test("without a server name, the address's last part is used", () => {
    assert.equal(fileNameFor("https://example.com/files/My%20Form.pdf?x=1", null), "My Form.pdf");
    assert.equal(fileNameFor("https://example.com/", null), "document.pdf");
    assert.equal(fileNameFor("not a url", null), "document.pdf");
    assert.equal(fileNameFor("https://example.com/download?id=7", 'attachment; filename="Report.pdf"'), "Report.pdf");
});
