import { readFileSync, renameSync, unlinkSync, writeFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { resolve } from "node:path";

const target = fileURLToPath(new URL("../../Assets/_Project/ScriptableObjects/MatchTiming.asset", import.meta.url));
const fields = {
  C7: "relaxed", E7: "fast",
  D8: "cardTurn", D9: "cardColour", D10: "cardChallenge", D11: "horseTurn",
  D12: "streetTurn", D13: "streetReserve", D14: "streetAuction", D15: "streetTrade",
  D16: "rowTurn", D17: "fuseTurn", D18: "fuseChoice", B29: "idleWait",
  B54: "botShortest", B55: "botLongest", B57: "cardCatch", B58: "cardCatchWindow",
  B59: "cardForced", B60: "cardScores", B61: "horseAuto"
};
const optional = new Set(["botShortest", "botLongest", "streetReserve", "cardCatch", "cardCatchWindow", "cardForced", "horseAuto"]);

// A quoted Google Sheets cell can span lines or contain commas and escaped quotes.
function rowsOf(csv) {
  csv = csv.replace(/^\uFEFF/, "").replace(/\r\n?/g, "\n");
  const rows = [[]];
  const token = /(?:"((?:[^"]|"")*)"|([^",\n]*))(,|\n|$)/y;
  while (token.lastIndex < csv.length) {
    const match = token.exec(csv);
    if (!match) throw Error("Invalid CSV quoting on row " + rows.length);
    rows.at(-1).push((match[1]?.replaceAll('""', '"') ?? match[2]).trim());
    if (match[3] === "\n") rows.push([]);
  }
  return rows;
}

export function preview(csv, original) {
  const rows = rowsOf(csv);
  const values = {};
  const changes = [];
  let output = original;
  for (const [cell, field] of Object.entries(fields)) {
    const raw = rows[Number(cell.slice(1)) - 1]?.[cell.charCodeAt(0) - 65] ?? "";
    const numeric = raw.replace(",", ".").replace(/^[x×]\s*|\s*[x×]$/i, "");
    if (!/^\d+(?:\.\d+)?$/.test(numeric)) throw Error(cell + " must contain a number for " + field);
    const value = Number(numeric);
    const min = field === "idleWait" ? 2.5 : optional.has(field) ? 0 : field === "fast" ? 0.1 : 1;
    const max = field === "idleWait" ? 60 : field === "fast" ? 1 : field === "relaxed" ? 10 : 3600;
    if (!(value >= min && value <= max)) throw Error(cell + " outside " + min + " to " + max);
    const next = values[field] = field === "idleWait" ? Number((value * 60).toFixed(6)) : value;
    const pattern = new RegExp("^  " + field + ": (\\d+(?:\\.\\d+)?)\\r?$", "gm");
    const matches = [...original.matchAll(pattern)];
    if (matches.length !== 1) throw Error("Missing or ambiguous asset field " + field);
    const old = matches[0][1];
    if (Number(old) !== next) {
      changes.push({ cell, field, from: Number(old), to: next });
      output = output.replace(pattern, line => line.replace(old, String(next)));
    }
  }
  if (values.botShortest > values.botLongest) throw Error("Bot delays are reversed");
  if (values.cardCatch > values.cardCatchWindow) throw Error("Catch delay exceeds the window");
  return { output, changes };
}

export function importGeneral(csv, apply = false, path = target) {
  const original = readFileSync(path, "utf8");
  const { output, changes } = preview(csv, original);
  if (apply && changes.length) {
    // Replace once, on the same volume. Until rename succeeds the original is untouched.
    const temp = path + "." + process.pid + ".tmp";
    writeFileSync(temp, output, { flag: "wx" });
    try {
      if (readFileSync(path, "utf8") !== original) throw Error("Asset changed during import");
      renameSync(temp, path);
    } catch (error) {
      unlinkSync(temp);
      throw error;
    }
  }
  return changes;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const [file, flag, ...extra] = process.argv.slice(2);
  if (!file || (flag && flag !== "--apply") || extra.length) throw Error("Usage: node tools/import-balance.mjs General.csv [--apply]");
  const changes = importGeneral(readFileSync(file, "utf8"), !!flag);
  console.table(changes);
  console.log(flag ? "Applied " + changes.length + " changes" : "Preview only. Pass --apply to update MatchTiming.");
}
