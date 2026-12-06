import { readFileSync } from "node:fs";
import { spawn } from "node:child_process";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const webRoot = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const repoRoot = resolve(webRoot, "..");
const envFile = resolve(repoRoot, ".env");

try {
  const contents = readFileSync(envFile, "utf8");
  for (const line of contents.split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith("#")) continue;

    const separator = trimmed.indexOf("=");
    if (separator < 1) continue;

    const name = trimmed.slice(0, separator).trim();
    let value = trimmed.slice(separator + 1).trim();
    if ((value.startsWith('"') && value.endsWith('"')) || (value.startsWith("'") && value.endsWith("'"))) {
      value = value.slice(1, -1);
    }
    if (process.env[name] === undefined) process.env[name] = value;
  }
} catch (error) {
  if (error?.code !== "ENOENT") throw error;
}

process.env.API_BASE_URL ??= "http://127.0.0.1:5080";
process.env.PLATFORM_HOST ??= "localhost";

const nextCli = resolve(webRoot, "node_modules/next/dist/bin/next");
const args = process.argv.slice(2);
if (!args.includes("--hostname") && !args.includes("-H")) args.push("--hostname", "0.0.0.0");

const child = spawn(process.execPath, [nextCli, "dev", ...args], {
  cwd: webRoot,
  env: process.env,
  stdio: "inherit",
});

child.on("exit", code => process.exit(code ?? 1));
child.on("error", error => {
  console.error("Could not start the Next.js Development server:", error);
  process.exit(1);
});
