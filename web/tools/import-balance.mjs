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

// Each entry identifies both the coordinates and expected row label. Multiple
// cells may map to one runtime setting only if their exported values agree.
const sheets = new Map([
  ["Last Card", {
    title: "Last Card", target: "LastCardRules",
    fields: [
      ["B8", "Cards dealt to each player", "handSize", 1, 12],
      ["B14", "Draw Two", "drawTwo", 1, 50],
      ["B15", "Wild Draw Four", "wildDrawFour", 1, 50],
      ["B17", "Extra cards for losing a challenge", "lostChallengeExtra", 0, 50],
      ["B19", "Missed Last card call, when caught", "missedCall", 0, 50],
      ["B20", "Points to win a points race", "raceTarget", 1, 10000],
      ["B21", "Turns before a round is stopped", "maxTurns", 10, 10000],
    ],
  }],
  ["Home Stretch", {
    title: "Home Stretch", target: "HomeStretchRules",
    fields: [
      ["B7 C7", "Horses per player · standard", "horses", 1, 4],
      ["B8 C8", "Horses per player in Quick mode", "quickHorses", 1, 4],
      ["B13 C13", "Bonus rolls in a row that end the turn", "bonusLimit", 2, 100],
    ],
  }],
  ["Street Economy", {
    title: "Billion Street: economy", target: "BillionStreetRules",
    fields: [
      ["B5", "Starting money", "startingMoney", 1, 100000,"coins"],
      ["B6", "Extra starting money for each later seat in turn order", "laterSeatMoney", 0, 10000,"coins"],
      ["B7", "Salary for passing Start", "salary", 0, 10000,"coins"],
      ["B8", "Land rent multiplier for a full colour group", "groupMultiplier", 1, 20,"multiple"],
      ["B9", "Sale to the bank, share of what was paid", "sellRate", 0, 1,"share"],
      ["B10", "Buy out an opponent's city, multiple of its value", "buyoutRate", 1, 20,"multiple"],
      ["B18", "Building cost", "houseCostShare", 0.01, 10,"share"],
      ["C18", "Building cost", "landmarkCostShare", 0.01, 10,"share"],
      ["B22", "Money a bot keeps back when it buys or builds", "botReserve", 0, 100000,"coins"],
      ["B23", "Extra money a bot keeps back when it buys out a city", "botBuyoutExtra", 0, 100000,"coins"],
    ],
  }],
  ["Street Presets", {
    title: "Billion Street: match presets", target: "BillionStreetRules",
    fields: [
      ["B5", "Round cap", "quickRounds", 1, 500],
      ["C5", "Round cap", "classicRounds", 1, 500],
      ["C6", "Time cap", "classicMinutes", 1, 300],
    ],
  }],
  ["Five in a Row", {
    title: "Five in a Row", target: "FiveInARowRules",
    fields: [
      ["B12", "Drawn games that end a match between two players", "drawLimit", 1, 50],
      ["B30", "Own lines count for", "ownPercent", 1, 500,"percent"],
      ["B31", "Easy: chance of a mistake on purpose", "easyMistakePercent", 0, 100,"percent"],
      ["B32", "Easy: a mistake is picked from the best", "easyMistakeChoices", 1, 50],
      ["B33", "Easy: random spread in each square's points", "easyBlurPercent", 0, 100,"percent"],
      ["B34", "Normal and Hard: random spread in each square's points", "blurPercent", 0, 100,"percent"],
      ["B35", "Hard: fours in a row it follows", "searchDepth", 1, 12],
      ["B36", "Hard: moves it looks ahead", "lookAhead", 1, 6],
      ["B37", "Hard: answers it tries for each move", "lookAheadChoices", 2, 12],
      ["B38", "Hard: squares it tries when it looks for a forced win", "searchChoices", 1, 50],
      ["B39", "Hard: most positions in one frame", "searchSlice", 10, 5000],
    ],
  }],
  ["Short Fuse", {
    title: "Short Fuse", target: "ShortFuseRules",
    fields: [
      ["B8", "Cards dealt to each player", "handSize", 1, 11],
      ["B11", "Players from which the bigger deck is used", "bigTable", 2, 7],
      ["B12", "Cards seen with Peek", "peekCount", 1, 5],
      ["B13", "Turns the next player takes after Pass the Box", "boxTurns", 1, 4],
    ],
  }],
  ["Full Moon", {
    title: "Full Moon", target: "MatchTiming",
    fields: [
      ["C22", "Looking at your role", "moonRoles", 1, 300,"seconds"],
      ["C23", "Night", "moonNight", 1, 300,"seconds"],
      ["C24", "Night when you have nothing to do", "moonShortNight", 1, 300,"seconds"],
      ["C25", "Rest of the night after your pick", "moonAfterPick", 1, 300,"seconds"],
      ["C26 C31", ["Morning news", "Result of the vote"], "moonNews", 1, 300, "seconds"],
      ["C30", "Vote", "moonVote", 1, 300,"seconds"],
      ["C32", "Talk or vote ends after everyone is done", "moonAllIn", 0.1, 60,"seconds"],
      ["C33", "Bots act after, earliest", "moonBotShortest", 0.1, 60,"seconds"],
      ["C34", "Bots act after, latest", "moonBotLongest", 0.1, 60,"seconds"],
    ],
  }],
  ["Full Moon online", {
    title: "Full Moon", target: "village.ts",
    fields: [
      ["B22", "Looking at your role", "roles", 1, 300,"seconds"],
      ["B23", "Night", "night", 1, 300,"seconds"],
      ["B26", "Morning news", "morning", 1, 300,"seconds"],
      ["B30", "Vote", "vote", 1, 300,"seconds"],
      ["B31", "Result of the vote", "verdict", 1, 300,"seconds"],
      ["B32", "Talk or vote ends after everyone is done", "allInSeconds", 0.1, 60,"seconds"],
      ["B33 B34", ["Bots act after, earliest", "Bots act after, latest"], "botSeconds", 0.1, 60, "seconds"],
    ],
  }],
]);

function pathFor(sheet) {
  if (sheet === "General") return target;
  const spec = sheets.get(sheet);
  if (!spec) throw Error("Unknown sheet. Choose General or " + [...sheets.keys()].join(", "));
  if (spec.target === "village.ts") return fileURLToPath(new URL("../src/village.ts", import.meta.url));
  return resolve(target, "..", spec.target + ".asset");
}

function readSetting(rows, cell, label, min, max, unit) {
  const row = rows[Number(cell.slice(1)) - 1];
  if (row?.[0] !== label) throw Error(cell + ": expected row " + label);
  let raw = row[cell.charCodeAt(0) - 65] ?? "";
  if (unit === "coins" && /^\d{1,3}([.,]\d{3})+$/.test(raw)) raw = raw.replace(/[.,]/g, "");
  if (unit === "multiple") raw = raw.replace(/[x×]$/i, "");
  if (unit === "share" || unit === "percent") {
    if (!raw.endsWith("%")) throw Error(cell + ": expected a percentage");
    raw = raw.slice(0, -1);
  }
  if (!/^\d+(?:[.,]\d{1,6})?$/.test(raw)) throw Error(cell + ": invalid number");
  const value = Number(raw.replace(",", ".")) / (unit === "share" ? 100 : 1);
  if (value < min || value > max || (unit !== "seconds" && unit !== "share" && !Number.isInteger(value)))
    throw Error(cell + ": invalid " + label + " (range " + min + " to " + max + ")");
  return value;
}

function previewGame(sheet, rows, original) {
  const spec = sheets.get(sheet);
  if (!spec || rows[0][0] !== spec.title) throw Error("Wrong CSV for " + sheet);
  const changes = [];
  const values = {};
  let output = original;
  const comma = spec.target === "village.ts" ? "," : "";
  for (const [cells, label, field, min, max, unit] of spec.fields) {
    const numbers = cells.split(" ").map((cell, i) =>
      readSetting(rows, cell, Array.isArray(label) ? label[i] : label, min, max, unit));
    const to = values[field] = numbers[0];
    if (numbers.some(n => n !== to)) throw Error(cells + " must match for " + field);
    const pattern = new RegExp("^  " + field + ": (\\d+(?:\\.\\d+)?)" + comma + "\\r?$", "gm");
    const matches = [...original.matchAll(pattern)];
    if (matches.length !== 1) throw Error("Missing or ambiguous field " + field);
    const from = Number(matches[0][1]);
    if (from === to) continue;
    changes.push({ cell: cells, field, from, to });
    output = output.replace(pattern, line => line.replace(matches[0][1], String(to)));
  }
  if (values.quickHorses > values.horses) throw Error("Quick cannot use more horses than standard");
  if (values.moonBotShortest > values.moonBotLongest) throw Error("Bot delays are reversed");
  if (values.moonShortNight > values.moonNight || values.moonAfterPick > values.moonNight)
    throw Error("Practice night shortcuts exceed night length");
  if (values.botSeconds >= Math.min(values.night, values.vote, 60)) throw Error("Bots must act before the phase ends");
  if (sheet === "Short Fuse") {
    // Read the current serialized decks rather than trusting computed sheet totals.
    for (let seats = 2; seats <= 6; seats++) {
      const key = seats >= values.bigTable ? "bigCounts" : "counts";
      const hex = original.match(new RegExp("^  " + key + ": ([0-9a-f]+)i?\\r?$", "mi"))?.[1];
      if (!hex || hex.length % 8) throw Error("Invalid deck " + key);
      const deck = Buffer.from(hex, "hex");
      let cards = 0;
      for (let i = 0; i < deck.length; i += 4) cards += deck.readInt32LE(i);
      if (values.handSize * seats >= cards) throw Error("Too few cards for " + seats + " players");
    }
  }
  return { output, changes };
}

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

export function preview(csv, original, sheet = "General") {
  const rows = rowsOf(csv);
  if (sheet !== "General") return previewGame(sheet, rows, original);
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
  return importSheet("General", csv, apply, path);
}

export function importSheet(sheet, csv, apply = false, path = pathFor(sheet)) {
  const original = readFileSync(path, "utf8");
  const { output, changes } = preview(csv, original, sheet);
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
  const args = process.argv.slice(2);
  const sheet = args[0] === "--sheet" ? args.splice(0, 2)[1] : "General";
  const [file, flag, ...extra] = args;
  if (!file || (flag && flag !== "--apply") || extra.length) throw Error("Usage: node tools/import-balance.mjs [--sheet NAME] export.csv [--apply]");
  const changes = importSheet(sheet, readFileSync(file, "utf8"), !!flag);
  console.table(changes);
  console.log(flag ? "Applied " + changes.length + " changes" : "Preview only. Pass --apply to update " + pathFor(sheet));
}
