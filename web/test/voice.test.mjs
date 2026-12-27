// Real voice between Chrome tabs. Chrome's pretend microphone beeps once a second, so sound that arrives can be measured.
import assert from "node:assert/strict";
import { after, before, describe, test } from "node:test";
import { chromium } from "playwright-core";
import { startServer } from "../tools/server.mjs";

let server;
let browser;
before(async () => {
  server = await startServer({ forceLocal: true, persist: false, voiceTest: true });
  browser = await chromium.launch({
    channel: process.env.VOICE_BROWSER || "chrome",
    args: ["--use-fake-device-for-media-stream", "--use-fake-ui-for-media-stream", "--autoplay-policy=user-gesture-required"],
  });
});
after(async () => {
  await browser?.close();
  await server?.close();
});

async function enter(room, name, prepare, at = server) {
  const page = await (await browser.newContext()).newPage();
  if (prepare) await page.addInitScript(prepare);
  await page.goto(at.url + "/voice-test.html");
  await page.fill("#code", room);
  await page.fill("#name", name);
  await page.click("#enter button");
  await page.waitForFunction(() => document.getElementById("status").textContent === "open");
  return page;
}

async function join(page) {
  await page.click("#join");
  await voiceIs(page, "on");
}

const voiceIs = (page, state) => page.waitForFunction((s) => document.getElementById("voice").textContent === s, state, { timeout: 10_000 });
const hears = (page, count) => page.waitForFunction((n) => document.querySelectorAll("audio").length === n, count, { timeout: 10_000 });

/** How much sound each live incoming voice brought during `ms`. */
async function soundIn(page, ms = 1500) {
  const read = () =>
    page.evaluate(async () => {
      const { pc, players } = window.room.voice;
      const active = new Set([...players.values()].map((player) => player.srcObject.getAudioTracks()[0].id));
      const mids = new Set(pc.getTransceivers().filter((t) => active.has(t.receiver.track.id)).map((t) => t.mid));
      const stats = [...(await pc.getStats()).values()];
      return Object.fromEntries(stats.filter((s) => s.type === "inbound-rtp" && mids.has(s.mid)).map((s) => [s.mid, { energy: s.totalAudioEnergy ?? 0, packets: s.packetsReceived }]));
    });
  const first = await read();
  await page.waitForTimeout(ms);
  const second = await read();
  return Object.keys(second).map((mid) => ({
    energy: second[mid].energy - (first[mid]?.energy ?? 0),
    packets: second[mid].packets - (first[mid]?.packets ?? 0),
  }));
}

// Real-time audio is sensitive to CPU contention. Set VOICE_CONCURRENCY=3 for the stress run.
test("independent tabs transfer one seat, reload it and allow another profile", async () => {
  const first = await enter("TAB234", "Mai");
  const context = first.context();
  const open = async (page, name) => {
    await page.goto(server.url + "/voice-test.html");
    await page.evaluate((name) => window.room.open("", "TAB234", { name, avatar: "fox", grownUp: true, join: true }), name);
    await page.waitForFunction(() => document.getElementById("status").textContent === "open");
    return page.evaluate(() => window.room.credentials.id);
  };
  try {
    const id = await first.evaluate(() => window.room.credentials.id);
    const second = await context.newPage();
    assert.equal(await open(second, "Mai"), id);
    await first.waitForFunction(() => document.getElementById("status").textContent.includes("4001"));
    assert.equal(await open(second, "Mai"), id);
    assert.notEqual(await open(await context.newPage(), "An"), id);
    assert.equal(await open(first, "Mai"), id);
    assert.equal(await first.locator("#people li").count(), 2);
  } finally {
    await context.close();
  }
});

describe("voice", { concurrency: Number(process.env.VOICE_CONCURRENCY || 1) }, () => {
  test("three people hear each other; mute, leave and reconnect work", async () => {
    const pages = await Promise.all(["An", "Binh", "Chi"].map((name) => enter("VOICE1", name)));
    await Promise.all(pages.map(join));
    await Promise.all(pages.map((page) => hears(page, 2)));
    for (const voices of await Promise.all(pages.map((page) => soundIn(page)))) {
      assert.equal(voices.length, 2);
      for (const voice of voices) assert.ok(voice.energy > 1e-4, "sound arrives: " + JSON.stringify(voice));
    }
    const [an, binh, chi] = pages;
    await binh.waitForSelector("li.speaking", { timeout: 5000 });

    // Muted: silence arrives, the track stays alive, and the microphone is closed.
    await an.click("#mute");
    await binh.waitForFunction(() => document.getElementById("people").textContent.includes("muted"));
    await binh.waitForTimeout(1500); // the last beep fades out first
    const quiet = (await soundIn(binh)).sort((a, b) => a.energy - b.energy);
    assert.ok(quiet[0].energy < 1e-6, "muted is silent: " + JSON.stringify(quiet));
    assert.ok(quiet[0].packets > 0, "muted still sends something");
    assert.ok(quiet[1].energy > 1e-4, "the other voice goes on");
    assert.equal(await an.evaluate(() => window.room.voice.mic), null);
    await an.click("#mute");
    await an.waitForFunction(() => !!window.room.voice.mic);
    await binh.waitForTimeout(500);
    for (const voice of await soundIn(binh)) assert.ok(voice.energy > 1e-4, "unmuted again: " + JSON.stringify(voice));

    // Push to talk: nothing is sent until the key is held.
    await an.evaluate(() => window.room.voice.setHoldToTalk(true, false));
    await binh.waitForTimeout(1500); // the last beep fades out first
    const held = await soundIn(binh);
    assert.ok(held.some((voice) => voice.energy < 1e-6), "not held: silent: " + JSON.stringify(held));
    await an.evaluate(() => window.room.voice.setHoldToTalk(true, true));
    await binh.waitForTimeout(500);
    assert.ok((await soundIn(binh)).every((voice) => voice.energy > 1e-4), "held: heard");
    await an.evaluate(async () => {
      const voice = window.room.voice;
      await voice.setMuted(true);
      voice.setHoldToTalk(true, true);
    });
    await an.waitForFunction(() => window.room.voice.mic?.enabled);
    await an.evaluate(() => window.dispatchEvent(new Event("blur")));
    await an.waitForFunction(() => window.room.voice.muted && !window.room.voice.mic);
    await an.evaluate(() => window.room.voice.setMuted(false));
    // A focus change releases V by design. Test reconnect with an open microphone.
    await an.evaluate(() => window.room.voice.setHoldToTalk(false, false));

    await chi.click("#leave");
    await Promise.all([hears(an, 1), hears(binh, 1), hears(chi, 0), voiceIs(chi, "off")]);
    await join(chi);
    await Promise.all(pages.map((page) => hears(page, 2)));

    // The connection drops for a moment: everyone ends up hearing everyone again.
    await an.evaluate(() => window.room.socket.close());
    await voiceIs(an, "joining");
    await voiceIs(an, "on");
    await Promise.all(pages.map((page) => hears(page, 2)));
    // A track may exist before the first audio packet. Require fresh sound from both current tracks.
    const deadline = Date.now() + 10_000;
    let again;
    do {
      again = await soundIn(binh);
      if (again.length === 2 && again.every((v) => v.packets > 0 && v.energy > 1e-4)) break;
    } while (Date.now() < deadline);
    assert.equal(again.length, 2);
    for (const voice of again) assert.ok(voice.packets > 0 && voice.energy > 1e-4, "after reconnect: " + JSON.stringify(voice));
    await Promise.all(pages.map((page) => page.context().close()));
  });

  test("a refused microphone still lets you listen", async () => {
    const an = await enter("VOICE2", "An");
    await join(an);
    const binh = await enter("VOICE2", "Binh", () => {
      window.news = [];
      navigator.mediaDevices.getUserMedia = async () => {
        throw new DOMException("No", "NotAllowedError");
      };
    });
    await join(binh);
    await hears(binh, 1);
    assert.match(await binh.textContent("#log"), /needs the microphone/);
    assert.equal(await binh.textContent("#mute"), "Unmute");
    const [voice] = await soundIn(binh);
    assert.ok(voice.energy > 1e-4);
    // The reason comes after "muted", so it is what stays on the screen.
    await binh.evaluate(() => {
      const pass = window.room.onEvent;
      window.room.onEvent = (event) => (["voice", "mic"].includes(event.t) && window.news.push(event), pass(event));
    });
    await binh.click("#mute");
    await binh.waitForFunction(() => window.news.some((event) => event.t === "mic"));
    const news = await binh.evaluate(() => window.news);
    assert.deepEqual(news.at(-1), { t: "mic", ok: false });
    assert.equal(news.at(-2).muted, true);
    await Promise.all([an, binh].map((page) => page.context().close()));
  });

  test("a quiet microphone arrives louder, and goes on when the browser pauses our sound", async () => {
    const an = await enter("VOICE4", "An", () => {
      navigator.mediaDevices.getUserMedia = async () => {
        const context = new AudioContext();
        const tone = new OscillatorNode(context, { frequency: 300 });
        const quiet = new GainNode(context, { gain: 0.03 });
        const output = context.createMediaStreamDestination();
        tone.connect(quiet).connect(output);
        tone.start();
        return output.stream;
      };
    });
    const binh = await enter("VOICE4", "Binh");
    await join(an);
    await binh.evaluate(() => window.room.voice.join(true));
    await voiceIs(binh, "on");
    await hears(binh, 1);
    await binh.waitForTimeout(1000);
    const [boosted] = await soundIn(binh);
    assert.ok(await an.evaluate(() => window.room.voice.sender.sender.track === window.room.voice.boosted));

    await an.evaluate(() => window.room.voice.audio.suspend());
    await an.waitForFunction(() => window.room.voice.sender.sender.track === window.room.voice.mic);
    await binh.waitForTimeout(1000);
    const [plain] = await soundIn(binh);
    assert.ok(plain.energy > 1e-5, "still heard: " + JSON.stringify(plain));
    // 6 dB is 4 times the energy.
    assert.ok(boosted.energy > plain.energy * 4, `louder: ${boosted.energy} against ${plain.energy}`);
    await Promise.all([an, binh].map((page) => page.context().close()));
  });

  test("sound the browser blocked starts with one tap", async () => {
    const an = await enter("VOICE3", "An");
    await join(an);
    // Blocked the way a browser does it, for a player who joined without a tap.
    const binh = await enter("VOICE3", "Binh", () => {
      const play = HTMLMediaElement.prototype.play;
      let tapped = false;
      addEventListener("pointerdown", (event) => (tapped ||= event.target.id === "log"), true);
      HTMLMediaElement.prototype.play = function () {
        return tapped ? play.call(this) : Promise.reject(new DOMException("No", "NotAllowedError"));
      };
    });
    await binh.evaluate(() => window.room.voice.join(true));
    await binh.waitForFunction(() => document.getElementById("note").textContent.includes("Tap"));
    await binh.click("#log");
    await binh.waitForFunction(() => document.getElementById("note").textContent === "");
    assert.equal(await binh.evaluate(() => window.room.voice.tapNeeded), false);
    await Promise.all([an, binh].map((page) => page.context().close()));
  });

  test("by night nobody can see that a wolf starts to talk, and in the morning everyone can", async () => {
    const night = await startServer({ forceLocal: true, persist: false, voiceTest: true, vars: { MOON_SPEED: "2" } });
    const pages = [];
    try {
      pages.push(...await Promise.all(["An", "Binh", "Chi", "Dung", "Em", "Giang"].map((name) => enter("VOICE9", name, undefined, night))));
      await Promise.all(pages.map(async (page) => {
        await page.evaluate(() => {
          window.got = [];
          const receive = window.room.onEvent;
          window.room.onEvent = (event) => { window.got.push(event); receive(event); };
          window.room.voice.join(true);
        });
        await voiceIs(page, "on");
      }));
      await Promise.all(pages.map((page) => page.waitForFunction(() => [...document.querySelectorAll("li")].filter((row) => row.textContent.includes("in voice, muted")).length === 6)));
      for (const page of pages) await page.evaluate(() => window.room.send({ t: "ready", on: true }));
      await pages[0].waitForFunction(() => new Set(window.got.filter((event) => event.t === "person" && event.person.ready).map((event) => event.person.id)).size === 6);
      // Whoever is host starts the game: the others are not listened to.
      for (const page of pages) await page.evaluate(() => window.room.send({ t: "moon-start", bots: 0, talk: 60 }));
      const phase = (page, name) => page.waitForFunction((n) => window.got.findLast((event) => event.t === "moon")?.moon.phase === n, name, { timeout: 15_000 });
      await Promise.all(pages.map((page) => phase(page, "night")));
      const isWolf = await Promise.all(pages.map((page) => page.evaluate(() => {
        const { moon } = window.got.findLast((event) => event.t === "moon");
        window.got.length = 0;
        return moon.players[moon.you].role === "wolf";
      })));
      const wolf = isWolf.indexOf(true);
      const partner = isWolf.lastIndexOf(true);
      const name = await pages[wolf].inputValue("#name");
      await Promise.all(pages.map((page, i) => hears(page, isWolf[i] ? 1 : 0)));
      await pages[wolf].evaluate(() => window.room.voice.setMuted(false));
      // Inspect ordered events across the whole night. A DOM snapshot can miss the speaking ring
      // or accidentally read the next phase while moving between six tabs.
      await Promise.all(pages.map((page) => page.waitForFunction(() => window.got.some((e) => e.t === "moon" && e.moon.phase === "morning"), null, { timeout: 25_000 })));
      for (const [index, page] of pages.entries()) {
        const events = await page.evaluate(() => window.got.slice(0, window.got.findIndex((e) => e.t === "moon" && e.moon.phase === "morning")));
        if (!isWolf[index]) assert.deepEqual(events.filter((e) => e.t === "person" || (e.t === "speaking" && e.on)), []);
        if (index === partner) {
          const changed = events.find((e) => e.t === "person" && e.person.name === name && e.person.voice && !e.person.muted);
          assert.ok(changed, "the other wolf saw the unmute during the night");
          assert.ok(events.some((e) => e.t === "speaking" && e.on && e.id === changed.person.id), "the other wolf saw the ring during the night");
        }
      }
      await Promise.all(pages.map((page) => page.waitForFunction((n) => [...document.querySelectorAll("li")].some((li) => li.textContent.startsWith(n) && li.textContent.endsWith(", in voice")), name)));
    } finally {
      await Promise.all(pages.map((page) => page.context().close()));
      await night.close();
    }
  });

  test("the ninth talker is told voice is full, and others can take a free place", async () => {
    const pages = await Promise.all(Array.from({ length: 9 }, (_, i) => enter("VOICE8", "P" + i)));
    for (const page of pages.slice(0, 8)) await page.click("#join");
    await Promise.all(pages.slice(0, 8).map((page) => voiceIs(page, "on")));
    await Promise.all(pages.slice(0, 8).map((page) => hears(page, 7)));
    await pages[8].click("#join");
    await pages[8].waitForFunction(() => document.getElementById("note").textContent === "Voice is full.");
    await pages[0].click("#leave");
    await hears(pages[1], 6);
    await join(pages[8]);
    await Promise.all(pages.slice(1).map((page) => hears(page, 7)));
    await Promise.all(pages.map((page) => page.context().close()));
  });
});
