// The rules of Full Moon (design doc: Next games), without timers or connections. The room server runs them for real
// games. The game has the same rules in C# (Scripts/Rules/FullMoon) for practice against bots.
// test/moon-cases.json is run against both: change the two together.

export type Role = "villager" | "wolf" | "seer" | "guard" | "witch" | "hunter" | "cupid";
export type Phase = "roles" | "night" | "morning" | "talk" | "vote" | "verdict" | "over" | "match" | "potions" | "shot";

/** No choice made, or nobody. */
export const NONE = -1;
/** Spend the healing potion on the pack’s target. */
export const HEAL = -3;
/** A vote for sending nobody away. */
export const SKIP = -2;
export const MOON_PLAYERS = { min: 5, max: 8 } as const;

/** The things a player can say with a button. "wolf" and "clear" are what a seer found. */
export const MOON_LINES = ["suspect", "trust", "seer", "wolf", "clear", "skip"] as const;
export type MoonLine = (typeof MOON_LINES)[number];

/** Something a player said with a button. `about` is a seat, or NONE. */
export interface Said {
  seat: number;
  line: MoonLine;
  about: number;
}

/** Everything about one game, in plain data. It holds every secret: only viewOf() may leave the server. */
export interface Moon {
  roles: Role[];
  alive: boolean[];
  phase: Phase;
  day: number;
  /** What each seat chose in this night or vote. */
  picks: number[];
  /** Who the guard protected last night, and may not protect again. */
  guarded: number;
  /** The seats the seer has checked. */
  checked: number[];
  /** Who wants to vote now. */
  ready: boolean[];
  /** Who went out this morning or in the last vote. */
  out: number;
  winner: "" | "village" | "wolves" | "lovers" | "draw";
  lovers: number[];
  fallen: number[];
  victim: number;
  healed: boolean;
  poisoned: boolean;
  shot: number;
  afterShot: "verdict" | "morning";
  said: Said[];
}

/** Picks a whole number from 0 up to, not including, `count`. */
export type Random = (count: number) => number;

/** What one player may see of one seat. */
export interface SeatView {
  id: string;
  name: string;
  avatar: string;
  bot: boolean;
  /** The person left, and a bot plays on for them. */
  away?: boolean;
  alive: boolean;
  /** Empty while this player may not know it. */
  role: Role | "";
  /** Your own choice, your pack's choices at night, and everyone's votes once they are counted. */
  pick: number;
  /** Has voted, or wants to vote now. */
  done: boolean;
  /** What the seer learned: "wolf", "clear" or nothing. */
  found: "wolf" | "clear" | "";
}

export interface MoonView {
  phase: Phase;
  day: number;
  /** Your seat, or NONE for someone who only watches. */
  you: number;
  out: number;
  winner: Moon["winner"];
  /** The guard may not protect this seat tonight. */
  guarded: number;
  /** The wolves cannot attack in this night. */
  quiet: boolean;
  partner: number;
  victim: number;
  canHeal: boolean;
  canPoison: boolean;
  fallen: number[];
  lovers: number[];
  players: SeatView[];
}

export interface MoonDeck { seer: boolean; guard: boolean; witch?: boolean; hunter?: boolean; cupid?: boolean }

// Reserve room for the pack and at least one ordinary villager.
export function minimumPlayers(deck: MoonDeck): number {
  return Math.max(5, 3 + [deck.seer, deck.guard, deck.witch, deck.hunter, deck.cupid].filter(Boolean).length);
}

export function rolesFor(players: number, deck: MoonDeck = { seer: true, guard: true }): Role[] {
  if (players < minimumPlayers(deck) || players > MOON_PLAYERS.max) throw new RangeError("Invalid Full Moon deck size");
  const roles: Role[] = [];
  if (deck.seer) roles.push("seer");
  if (deck.guard) roles.push("guard");
  if (deck.witch) roles.push("witch");
  if (deck.hunter) roles.push("hunter");
  if (deck.cupid) roles.push("cupid");
  roles.push("wolf");
  if (players >= 6 && deck.seer) roles.push("wolf");
  while (roles.length < players) roles.push("villager");
  return roles;
}

export function deal(players: number, random: Random, deck?: MoonDeck): Role[] {
  const roles = rolesFor(players, deck);
  for (let i = roles.length - 1; i > 0; i--) {
    const other = random(i + 1);
    [roles[i], roles[other]] = [roles[other]!, roles[i]!];
  }
  return roles;
}

export function start(roles: Role[]): Moon {
  return {
    roles,
    alive: roles.map(() => true),
    phase: "roles",
    day: 1,
    picks: roles.map(() => NONE),
    guarded: NONE,
    checked: [],
    ready: roles.map(() => false),
    out: NONE,
    winner: "",
    said: [],
    lovers: [], fallen: [], victim: NONE, healed: false, poisoned: false, shot: NONE, afterShot: "morning",
  };
}

// Give an unprotected two-wolf village one investigation before the first attack.
// A five-seat village without a Seer goes straight to discussion after Cupid.
const opening = (moon: Moon) => moon.roles.length === 5 && !moon.roles.includes("seer") ? "talk" : "night";
export const isQuietNight = (moon: Moon) => moon.phase === "night" && moon.day === 1
  && moon.roles.length >= 6 && moon.roles.includes("seer")
  && !(moon.roles.includes("witch") && moon.roles.includes("guard"));

export function canPick(moon: Moon, seat: number, target: number): boolean {
  const role = moon.roles[seat];
  if (moon.phase === "shot") return role === "hunter" && !moon.alive[seat] && moon.shot === NONE && moon.alive[target] === true;
  if (!moon.alive[seat]) return false;
  if (moon.phase === "match") return role === "cupid" && moon.lovers.length < 2 && moon.alive[target] === true && !moon.lovers.includes(target);
  if (moon.phase === "potions") return role === "witch" && (target === HEAL
    ? !moon.healed && moon.victim >= 0 : !moon.poisoned && moon.alive[target] === true);
  if (moon.phase === "vote") return target === SKIP || (target !== seat && moon.alive[target] === true && partnerOf(moon, seat) !== target);
  if (moon.phase !== "night" || moon.alive[target] !== true) return false;
  switch (moon.roles[seat]) {
    case "wolf":
      return !isQuietNight(moon) && moon.roles[target] !== "wolf";
    case "seer":
      // The answer comes at once, so there is no changing it.
      return target !== seat && moon.picks[seat] === NONE && !moon.checked.includes(target);
    case "guard":
      return target !== moon.guarded;
    default:
      return false;
  }
}

/** Chooses a player at night, or votes. False when the rules do not allow it. */
export function pick(moon: Moon, seat: number, target: number): boolean {
  if (!canPick(moon, seat, target)) return false;
  if (moon.phase === "shot") { moon.shot = target; return true; }
  if (moon.phase === "match") moon.lovers.push(target);
  if (moon.phase === "potions") {
    if (target === HEAL) { moon.healed = true; moon.victim = NONE; return true; }
    moon.poisoned = true;
  }
  moon.picks[seat] = target;
  if (moon.phase === "night" && moon.roles[seat] === "seer") moon.checked.push(target);
  return true;
}

/** "I want to vote now." */
export function wantVote(moon: Moon, seat: number): boolean {
  if (moon.phase !== "talk" || !moon.alive[seat] || moon.ready[seat]) return false;
  moon.ready[seat] = true;
  return true;
}

/** Says something with a button. Only the living, and only by day. */
export function say(moon: Moon, seat: number, line: MoonLine, about: number): boolean {
  if ((moon.phase !== "talk" && moon.phase !== "vote") || !moon.alive[seat] || !MOON_LINES.includes(line)) return false;
  const isAlone = line === "seer" || line === "skip";
  if (isAlone ? about !== NONE : about === seat || moon.roles[about] === undefined) return false;
  moon.said.push({ seat, line, about });
  return true;
}

/** Ends the phase that is running and starts the next one. */
export function next(moon: Moon, random: Random): void {
  switch (moon.phase) {
    case "roles":
      moon.phase = moon.roles.includes("cupid") ? "match" : opening(moon);
      break;
    case "match":
      while (moon.lovers.length < 2) {
        const choices = moon.roles.map((_, i) => i).filter(i => !moon.lovers.includes(i));
        moon.lovers.push(choices[random(choices.length)]!);
      }
      moon.phase = opening(moon);
      break;
    case "night":
      endNight(moon, random);
      break;
    case "potions":
      resolve(moon, "morning", [moon.victim, moon.picks[moon.roles.indexOf("witch")] ?? NONE]);
      break;
    case "shot": {
      const targets = moon.roles.map((_, i) => i).filter(i => moon.alive[i]);
      eliminate(moon, moon.shot >= 0 ? moon.shot : targets[random(targets.length)]!);
      moon.winner = winnerOf(moon);
      moon.phase = moon.afterShot;
      if (moon.phase === "verdict") return;
      break;
    }
    case "over":
      break;
    case "morning":
      moon.phase = moon.winner ? "over" : "talk";
      moon.ready.fill(false);
      break;
    case "talk":
      moon.phase = "vote";
      break;
    case "vote":
      resolve(moon, "verdict", [countVotes(moon)]);
      return;
    case "verdict":
      moon.phase = moon.winner ? "over" : "night";
      if (!moon.winner) moon.day++;
      break;
  }
  moon.picks.fill(NONE);
}

function endNight(moon: Moon, random: Random): void {
  const attacks = moon.picks.filter((target, seat) => target >= 0 && moon.alive[seat] && moon.roles[seat] === "wolf");
  const isAgreed = attacks.every((target) => target === attacks[0]);
  const victim = attacks.length === 0 ? NONE : isAgreed ? attacks[0]! : attacks[random(attacks.length)]!;
  const guard = moon.roles.findIndex((role, seat) => role === "guard" && moon.alive[seat]);
  moon.guarded = guard < 0 ? NONE : moon.picks[guard]!;
  moon.victim = victim === moon.guarded ? NONE : victim;
  const witch = moon.roles.indexOf("witch");
  if (moon.alive[witch] && !isQuietNight(moon)) moon.phase = "potions";
  else resolve(moon, "morning", [moon.victim]);
}

function partnerOf(moon: Moon, seat: number): number {
  return moon.lovers?.length === 2 && moon.lovers.includes(seat) ? moon.lovers.find(i => i !== seat)! : NONE;
}

function eliminate(moon: Moon, seat: number): void {
  for (const i of [seat, partnerOf(moon, seat)]) {
    if (!moon.alive[i]) continue;
    moon.alive[i] = false;
    moon.fallen.push(i);
  }
}

function resolve(moon: Moon, phase: "morning" | "verdict", targets: number[]): void {
  moon.fallen = [];
  for (const target of targets) eliminate(moon, target);
  moon.out = moon.fallen[0] ?? NONE;
  moon.phase = phase;
  if (moon.fallen.includes(moon.roles.indexOf("hunter")) && moon.alive.some(Boolean)) {
    moon.afterShot = phase;
    moon.shot = NONE;
    moon.phase = "shot";
  } else moon.winner = winnerOf(moon);
}

/** The player with the most votes. Nobody after a tie, or when Skip has as many. */
function countVotes(moon: Moon): number {
  const votes = moon.roles.map((_, seat) => moon.picks.filter((target) => target === seat).length);
  const skips = moon.picks.filter((target) => target === SKIP).length;
  const most = Math.max(...votes);
  const first = votes.indexOf(most);
  return most > skips && votes.lastIndexOf(most) === first ? first : NONE;
}

function winnerOf(moon: Moon): Moon["winner"] {
  const living = moon.roles.filter((_, seat) => moon.alive[seat]);
  const wolves = living.filter((role) => role === "wolf").length;
  if (!living.length) return "draw";
  if (moon.lovers?.length === 2 && moon.lovers.every(i => moon.alive[i]) && moon.lovers.filter(i => moon.roles[i] === "wolf").length === 1)
    return living.length === 2 ? "lovers" : "";
  return wolves === 0 ? "village" : wolves >= living.length - wolves ? "wolves" : "";
}

/** Everything one player may know, and nothing else. `you` is NONE for someone who only watches. */
export function viewOf(moon: Moon, you: number, people: { id: string; name: string; avatar: string; bot: boolean; away?: boolean }[]): MoonView {
  const yourRole = moon.roles[you];
  const witch = yourRole === "witch" && moon.phase === "potions" && moon.alive[you] === true;
  const isOver = moon.phase === "over";
  const isPack = (seat: number) => yourRole === "wolf" && moon.roles[seat] === "wolf";
  return {
    phase: moon.phase,
    day: moon.day,
    you,
    out: moon.phase === "morning" || moon.phase === "verdict" || isOver ? moon.out : NONE,
    winner: isOver ? moon.winner : "",
    guarded: yourRole === "guard" && moon.phase === "night" ? moon.guarded : NONE,
    quiet: isQuietNight(moon),
    partner: moon.phase === "match" ? NONE : partnerOf(moon, you),
    victim: witch ? moon.victim : NONE,
    canHeal: witch && !moon.healed && moon.victim >= 0,
    canPoison: witch && !moon.poisoned,
    fallen: ["morning", "verdict", "shot"].includes(moon.phase) ? moon.fallen ?? [] : [],
    lovers: isOver || yourRole === "cupid" ? moon.lovers ?? [] : [],
    players: moon.roles.map((role, seat) => ({
      ...people[seat]!,
      alive: moon.alive[seat]!,
      role: seat === you || isPack(seat) || !moon.alive[seat] || isOver ? role : "",
      pick: moon.phase === "shot" ? (seat === you && role === "hunter" ? moon.shot : NONE) : seat === you || moon.phase === "verdict" || (moon.phase === "night" && isPack(seat) && moon.alive[you]) ? moon.picks[seat]! : NONE,
      done: moon.phase === "vote" ? moon.picks[seat] !== NONE : moon.phase === "talk" && moon.ready[seat]!,
      found: yourRole === "seer" && moon.checked.includes(seat) ? (role === "wolf" ? "wolf" : "clear") : "",
    })),
  };
}

// ---- Bots ----

/** What a bot chooses now, or NONE. It only uses what its own seat may know. */
export function botPick(moon: Moon, seat: number, random: Random): number {
  const all = moon.roles.map((_, target) => target);
  const legal = all.filter(target => canPick(moon, seat, target)
    && !(moon.phase === "night" && moon.roles[seat] === "wolf" && target === partnerOf(moon, seat)));
  // Only the publicly chosen deck is used here, never another player's secret role.
  const seerInDeck = moon.roles.includes("seer");
  if (moon.phase === "potions" && canPick(moon, seat, HEAL)) {
    const urgent = moon.victim === seat || moon.victim === partnerOf(moon, seat) || moon.alive.filter(Boolean).length <= 3;
    if (urgent || random(seerInDeck ? 2 : 3) === 0) return HEAL;
  }
  if (legal.length === 0) return NONE;
  if (moon.phase === "potions") {
    const targets = legal.filter(i => i !== seat && i !== partnerOf(moon, seat) && i !== moon.victim);
    return targets.length && random(3) === 0 ? targets[random(targets.length)]! : NONE;
  }
  if (moon.phase === "match" || moon.phase === "shot") return legal[random(legal.length)]!;
  const isPack = (other: number) => moon.roles[seat] === "wolf" && moon.roles[other] === "wolf";
  const claims = [...moon.said].reverse().filter((said) => said.seat !== seat);
  if (moon.phase === "night") {
    const partner = all.find((other) => other !== seat && isPack(other) && moon.alive[other] && legal.includes(moon.picks[other]!));
    if (partner !== undefined) return moon.picks[partner]!;
    // The seer is worth killing, and worth protecting.
    const seer = claims.find((said) => (said.line === "seer" || said.line === "wolf" || said.line === "clear") && legal.includes(said.seat));
    // A public clearance is a weaker clue than naming a wolf. Sometimes the pack hunts elsewhere.
    // A claim without a protector can be bait. Never look up the claimant's role.
    if (seer && moon.roles[seat] !== "seer" && (moon.roles.includes("witch") || moon.roles.includes("guard")
      || (moon.roles.length > 6 && random(4) === 0))) {
      if (moon.roles.length < 6 || moon.roles[seat] !== "wolf" || seer.line !== "clear" || random(3) === 0) return seer.seat;
    }
    return legal[random(legal.length)]!;
  }
  const found = moon.roles[seat] === "seer" ? moon.checked.find((target) => moon.roles[target] === "wolf" && legal.includes(target)) : undefined;
  if (found !== undefined) return found;
  const named = claims.find((said) => said.line === "wolf" && moon.alive[said.about]);
  if (named) {
    // Voting for whoever the seer named, unless that is me or my pack.
    const target = named.about === seat || isPack(named.about) ? named.seat : named.about;
    if (legal.includes(target)) return target;
  }
  // Not my own pack, and nobody the seer has cleared.
  const wolf = moon.roles[seat] === "wolf";
  const village = moon.roles.length >= 6 && !wolf;
  const clear = village && claims.find(c => c.line === "clear" && moon.alive[c.seat] && moon.alive[c.about]);
  const doubtful = legal.filter(target => !isPack(target)
    && !(clear && (clear.seat === target || clear.about === target))
    && !(moon.roles[seat] === "seer" && moon.checked.includes(target)));
  // When the village can retaliate, wolves press accusations. Without powers villagers rally behind suspicion.
  const armed = Number(moon.roles.includes("witch")) + Number(moon.roles.includes("hunter"));
  if ((wolf && armed > 0) || (!wolf && !armed && !seerInDeck && random(2) === 0)) {
    const suspect = claims.find(c => c.line === "suspect" && doubtful.includes(c.about));
    if (suspect) return suspect.about;
  }
  const skip = wolf ? !armed && random(seerInDeck ? 4 : 3) === 0
    : !seerInDeck && armed > 0 && random(armed === 2 ? 3 : 10) === 0;
  return doubtful.length === 0 || skip ? SKIP : doubtful[random(doubtful.length)]!;
}

/** What a bot says today, or null. */
export function botSay(moon: Moon, seat: number, random: Random): Said | null {
  if (moon.phase !== "talk" || !moon.alive[seat]) return null;
  const others = moon.roles.map((_, target) => target).filter((target) => target !== seat && moon.alive[target]);
  if (moon.roles[seat] === "wolf" && moon.roles.includes("seer") && moon.roles.includes("witch") && moon.roles.length === 5 && random(3) === 0) {
    return { seat, line: "wolf", about: others[random(others.length)]! };
  }
  if (moon.roles[seat] === "seer") {
    const wolf = moon.checked.find((target) => moon.roles[target] === "wolf" && moon.alive[target]);
    if (wolf !== undefined) return { seat, line: "wolf", about: wolf };
    const clear = moon.checked.find(target => moon.alive[target]);
    if (moon.roles.length >= 6 && clear !== undefined) return { seat, line: "clear", about: clear };
  }
  if (random(3) > 0) return null;
  const safe = others.filter((target) => moon.roles[seat] !== "wolf" || moon.roles[target] !== "wolf");
  return { seat, line: random(4) === 0 ? "trust" : "suspect", about: safe[random(safe.length)]! };
}
