// Tiny local SMTP sink for development and smoke tests. It never forwards mail:
// every message is written to the output folder as a .eml file.
//
// Usage: node tools/smtp-sink.mjs [port] [outputDir]
// Defaults: port 2525, output folder ./smtp-out

import net from "node:net";
import fs from "node:fs";
import path from "node:path";

const port = Number(process.argv[2] ?? 2525);
const outDir = path.resolve(process.argv[3] ?? "smtp-out");
fs.mkdirSync(outDir, { recursive: true });

let sequence = 0;

const server = net.createServer((socket) => {
  let buffer = "";
  let inData = false;
  let dataLines = [];
  let envelope = { from: "", to: [] };

  const send = (line) => socket.write(`${line}\r\n`);

  send("220 smtp-sink ESMTP ready");

  socket.on("data", (chunk) => {
    buffer += chunk.toString("utf8");

    while (true) {
      if (inData) {
        const end = buffer.indexOf("\r\n.\r\n");
        if (end === -1) return;
        const rawData = buffer.slice(0, end);
        buffer = buffer.slice(end + 5);
        inData = false;

        // Unstuff leading dots, as required by RFC 5321.
        const lines = `${rawData}\r\n`.split("\r\n").slice(0, -1);
        dataLines.push(...lines.map((line) => (line.startsWith("..") ? line.slice(1) : line)));

        sequence += 1;
        const file = path.join(outDir, `${String(sequence).padStart(3, "0")}.eml`);
        fs.writeFileSync(file, dataLines.join("\r\n") + "\r\n", "utf8");
        console.log(`[smtp-sink] saved ${file} from=${envelope.from} to=${envelope.to.join(",")}`);

        dataLines = [];
        envelope = { from: "", to: [] };
        send("250 2.0.0 OK");
        continue;
      }

      const newline = buffer.indexOf("\r\n");
      if (newline === -1) return;
      const line = buffer.slice(0, newline);
      buffer = buffer.slice(newline + 2);
      const upper = line.toUpperCase();

      if (upper.startsWith("EHLO")) {
        send("250-smtp-sink");
        send("250 AUTH PLAIN LOGIN");
      } else if (upper.startsWith("HELO")) {
        send("250 smtp-sink");
      } else if (upper.startsWith("AUTH")) {
        send("235 2.7.0 Authentication successful");
      } else if (upper.startsWith("MAIL FROM:")) {
        envelope.from = line.slice(10).trim();
        send("250 2.1.0 OK");
      } else if (upper.startsWith("RCPT TO:")) {
        envelope.to.push(line.slice(8).trim());
        send("250 2.1.5 OK");
      } else if (upper === "DATA") {
        inData = true;
        send("354 End data with <CR><LF>.<CR><LF>");
      } else if (upper === "RSET") {
        envelope = { from: "", to: [] };
        send("250 2.0.0 OK");
      } else if (upper === "NOOP") {
        send("250 2.0.0 OK");
      } else if (upper === "QUIT") {
        send("221 2.0.0 Bye");
        socket.end();
      } else if (upper.length === 0) {
        // Ignore empty lines.
      } else {
        send("250 2.0.0 OK");
      }
    }
  });

  socket.on("error", (error) => {
    console.error(`[smtp-sink] socket error: ${error.message}`);
  });
});

server.listen(port, "127.0.0.1", () => {
  console.log(`[smtp-sink] listening on 127.0.0.1:${port}, writing to ${outDir}`);
});
