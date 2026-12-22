// Swear words are masked, never blocked, so a wrong match costs little. Whole words only: "class" and "Scunthorpe" pass.
const ENGLISH = [
  "fuck", "fucks", "fucked", "fucker", "fuckers", "fucking", "motherfucker", "motherfuckers", "motherfucking", "shit", "shits", "shitty",
  "bullshit", "bitch", "bitches", "asshole", "assholes", "arsehole", "bastard", "bastards", "cunt", "cunts", "dick", "dickhead", "cock",
  "cocksucker", "pussy", "slut", "sluts", "whore", "whores", "wanker", "twat", "nigger", "niggers", "nigga", "faggot", "faggots", "fag",
  "retard", "retarded", "rape", "rapist", "kys", "stfu", "wtf",
];
// Vietnamese is matched with its accents, because without them many of these are ordinary words.
const VIETNAMESE = [
  "địt", "đụ", "đéo", "lồn", "cặc", "buồi", "đĩ", "cứt", "đcm", "đkm", "đmm", "đm", "dcm", "dkm", "dmm", "vcl", "vkl", "clgt", "cmnr", "cmm",
];
const VIETNAMESE_PHRASES = ["địt mẹ", "đụ má", "đụ mẹ", "con đĩ", "óc chó", "mẹ mày", "đồ chó", "chó đẻ", "súc vật"];

const LOOKALIKES: Record<string, string> = { "0": "o", "1": "i", "3": "e", "4": "a", "5": "s", "7": "t", "@": "a", $: "s", "!": "i" };
const WORDS = new Set([...ENGLISH, ...VIETNAMESE]);
const PHRASES = VIETNAMESE_PHRASES.map((phrase) => new RegExp(`(?<![\\p{L}\\p{N}])${phrase.replace(" ", "\\s+")}(?![\\p{L}\\p{N}])`, "giu"));

const mask = (found: string) => found.replace(/\S/gu, "*");

/** The text with swear words turned into asterisks. */
export function clean(text: string): string {
  let result = text.normalize("NFC");
  for (const phrase of PHRASES) result = result.replace(phrase, mask);
  return result.replace(/[\p{L}\p{N}@$!]+/gu, (word) => {
    const lower = word.toLowerCase();
    // "shit!!!" keeps its exclamation marks; "sh1t" and "$hit" are read as the letters they stand for.
    const bare = lower.replace(/[!@$]+$/u, "");
    const spelled = [...bare].map((c) => LOOKALIKES[c] ?? c).join("");
    const squeezed = spelled.replace(/(.)\1{2,}/gu, "$1");
    const bad = [bare, spelled, squeezed].some((form) => WORDS.has(form));
    return bad ? mask(word.slice(0, bare.length)) + word.slice(bare.length) : word;
  });
}
