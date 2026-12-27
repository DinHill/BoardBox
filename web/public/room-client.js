// The browser's side of a room: the connection, chat messages and voice.
// The game (Plugins/WebGL/RoomBridge.jslib) and voice-test.html both use this one file. It keeps working while the
// tab is in the background, when the game itself is paused.
//
// Everything that happens comes out of `onEvent` as one object. Server messages (src/protocol.ts) pass straight
// through, except voice setup. This file adds:
//   { t: "status", state: "connecting" | "open" | "reconnecting" | "closed", reason }   reason: the close code
//   { t: "voice", state: "off" | "joining" | "on", muted, problem }   problem: "", or why voice ended
//   { t: "mic", ok }        the microphone was refused or unplugged (false), or opened (true)
//   { t: "tap", needed }    the browser blocks sound until the player taps the page
(() => {
  "use strict";

  const PING_MS = 25_000;
  const PONG_LIMIT_MS = 8_000;
  const RETRY_MS = [500, 1000, 2000, 4000, 8000];
  const BYE = 4000;
  const VOICE_TRIES = 4;
  const VOICE_LIMIT_MS = 20_000;
  const ICE_LIMIT_MS = 2_000;
  const LOST_LIMIT_MS = 5_000;
  /** How loud counts as speaking (0 to 1), and how long the ring stays on after the last loud moment. */
  const SPEAKING_LEVEL = 0.012;
  /** Microphones are often quiet. With the limiter after it, quiet speech gets about 9 dB louder and loud speech stays clean. */
  const MIC_BOOST = 1.5;
  const SPEAKING_HOLD_MS = 400;

  class Room {
    constructor(onEvent) {
      this.onEvent = onEvent;
      this.encoder = new TextEncoder();
      this.bytes = 0;
      this.sampleAt = performance.now();
      this.socket = null;
      this.voice = new Voice(this);
      addEventListener("online", () => this.wake());
      document.addEventListener("visibilitychange", () => {
        // The game stands still in the background, so another player's device looks after the bots.
        this.send({ t: "awake", on: !document.hidden });
        if (!document.hidden) this.wake();
      });
    }

    /** server: "https://site" or "" for this site. hello: { name, avatar, grownUp, token }. */
    open(server, code, hello) {
      this.close();
      this.url = new URL(`/api/room/${encodeURIComponent(code)}`, server || location.origin).href.replace(/^http/, "ws");
      this.memory = "boardbox.room." + code;
      this.hello = hello;
      this.tries = 0;
      // Only the same site, server, room and guest profile can exchange a seat.
      // Keep secrets out of permanent storage. A reload can still use its tab's copy.
      this.credentials = hello.join === false ? {} : recall(this.memory);
      if (!hello.token && typeof BroadcastChannel === "function") {
        try {
          const key = JSON.stringify([this.url, hello.name, hello.avatar, !!hello.grownUp]);
          this.tabs = new BroadcastChannel("boardbox.seat." + key);
          this.tabs.onmessage = ({ data }) => {
            if (!this.tabs) return;
            if (data.ask && this.credentials.secret) {
              this.tabs.postMessage({ reply: data.ask, seat: this.credentials });
            } else if (data.reply && data.reply === this.asking) {
              this.credentials = data.seat;
              this.begin();
            }
          };
          if (!this.credentials.secret && hello.join !== false) {
            this.asking = crypto.randomUUID();
            this.tabs.postMessage({ ask: this.asking });
            this.waiting = setTimeout(() => this.begin(), 200);
            return;
          }
        } catch { /* A restricted browser can still use session storage. */ }
      }
      this.begin();
    }

    begin() {
      clearTimeout(this.waiting);
      this.asking = null;
      this.connect("connecting");
    }

    /** Leaves the room for good. */
    close() {
      this.stopSharing();
      clearTimeout(this.retry);
      this.voice.leave();
      const socket = this.socket;
      this.drop();
      if (socket) socket.close(BYE);
      this.hello = null;
    }

    stopSharing() {
      clearTimeout(this.waiting);
      this.asking = null;
      this.tabs?.close();
      this.tabs = null;
      this.credentials = {};
    }

    send(message) {
      // Said again by itself after a reconnect.
      if (message.t === "age" && this.hello) this.hello.grownUp = message.grownUp;
      if (this.socket?.readyState !== WebSocket.OPEN) return false;
      const text = JSON.stringify(message);
      this.bytes += this.encoder.encode(text).length;
      this.socket.send(text);
      return true;
    }

    connect(state) {
      this.onEvent({ t: "status", state, reason: 0 });
      const socket = new WebSocket(this.url);
      this.latency = null;
      this.pingAt = null;
      this.socket = socket;
      this.watch(socket);
      socket.onopen = () => {
        if (socket !== this.socket) return socket.close(BYE);
        // A guest who refreshes the page comes back as the same person.
        this.send({ t: "hello", ...this.hello, ...this.credentials });
        this.pinger = setInterval(() => this.ping(), PING_MS);
      };
      socket.onmessage = (event) => {
        if (socket !== this.socket) return;
        clearTimeout(this.watchdog);
        this.bytes += this.encoder.encode(event.data).length;
        if (event.data !== "pong") this.receive(JSON.parse(event.data));
        else if (this.pingAt != null) this.latency = Math.round(performance.now() - this.pingAt);
      };
      socket.onclose = (event) => {
        if (socket === this.socket) this.lost(event.code);
      };
    }

    receive(message) {
      if (message.t === "welcome") {
        this.tries = 0;
        this.hello.join = true;
        this.hello.fromList = false;
        this.credentials = { id: message.id, secret: message.secret };
        remember(this.memory, this.credentials);
        this.onEvent({ t: "status", state: "open", reason: 0 });
        this.onEvent(message);
        if (document.hidden) this.send({ t: "awake", on: false });
        this.voice.back();
      } else if (message.t.startsWith("voice-")) {
        this.voice.receive(message);
      } else {
        this.onEvent(message);
      }
    }

    // Read only while Settings is open. Counts room payloads, excluding audio and framing.
    stats() {
      if (this.socket?.readyState !== WebSocket.OPEN) return "Room offline";
      const now = performance.now();
      const rate = this.bytes / Math.max(1, now - this.sampleAt);
      this.bytes = 0;
      this.sampleAt = now;
      if (this.pingAt == null || now - this.pingAt >= 5000) this.ping();
      const pc = this.voice.pc;
      if (pc && !this.readingStats) {
        this.readingStats = true;
        pc.getStats().then(report => {
          let lost = 0, received = 0;
          report.forEach(stat => {
            if (stat.type === "inbound-rtp" && stat.kind === "audio") {
              received += stat.packetsReceived || 0;
              lost += Math.max(0, stat.packetsLost || 0);
            }
          });
          if (this.voice.pc === pc) this.loss = received ? (100 * lost / (lost + received)).toFixed(1) + "% voice loss" : "Voice idle";
        }).catch(() => { this.loss = "Voice stats unavailable"; }).finally(() => { this.readingStats = false; });
      }
      if (!pc) this.loss = null;
      const ping = this.latency == null ? "Measuring ping" : this.latency + " ms ping";
      return ping + "  /  " + rate.toFixed(2) + " KB/s room data  /  " + (this.loss || (pc ? "Voice on" : "Voice off"));
    }

    ping() {
      if (this.socket?.readyState !== WebSocket.OPEN) return;
      this.pingAt = performance.now();
      this.bytes += 4;
      this.socket.send("ping");
      this.watch(this.socket);
    }

    /** A dead connection can look open for minutes: no answer in time counts as lost. */
    watch(socket) {
      clearTimeout(this.watchdog);
      this.watchdog = setTimeout(() => {
        if (socket !== this.socket) return;
        socket.close();
        this.lost(0);
      }, PONG_LIMIT_MS);
    }

    lost(code) {
      this.drop();
      this.voice.pause();
      if (code > BYE && code < 5000) {
        this.stopSharing();
        this.voice.leave();
        this.hello = null;
        this.onEvent({ t: "status", state: "closed", reason: code });
        return;
      }
      this.onEvent({ t: "status", state: "reconnecting", reason: code });
      const wait = RETRY_MS[Math.min(this.tries++, RETRY_MS.length - 1)];
      this.retry = setTimeout(() => this.connect("reconnecting"), wait * (0.75 + Math.random() / 2));
    }

    drop() {
      clearInterval(this.pinger);
      clearTimeout(this.watchdog);
      this.socket = null;
    }

    /** The network is back or the tab is in front again: check now instead of waiting. */
    wake() {
      if (!this.hello || this.asking) return;
      if (this.socket) return this.ping();
      clearTimeout(this.retry);
      this.connect("reconnecting");
    }
  }

  class Voice {
    constructor(room) {
      this.room = room;
      this.state = "off";
      /** The player asked to be in voice. Stays true through reconnects. */
      this.wanted = false;
      this.muted = true;
      this.holdToTalk = false;
      this.talkHeld = false;
      this.attempt = 0;
      this.tries = 0;
      this.pc = null;
      this.mic = null;
      /** Player ID to the <audio> element playing them. */
      this.players = new Map();
      this.volumes = new Map();
      this.work = Promise.resolve();
      this.tapNeeded = false;
      this.onTap = () => this.unblock();
      // The key can come up while another window is in front, where nobody sees it.
      addEventListener("blur", () => this.setHoldToTalk(this.holdToTalk, false));
    }

    /** Joins voice. Call it from a tap or click, or the browser may block sound until one. */
    join(muted) {
      if (this.wanted) return;
      if (!window.RTCPeerConnection || !navigator.mediaDevices) return this.end("unsupported");
      this.wanted = true;
      this.muted = muted;
      this.tries = 0;
      if (!this.audio) {
        this.audio = new AudioContext();
        // A phone can pause it, for a call for example. The plain microphone goes on then.
        this.audio.onstatechange = () => this.sendTrack();
      }
      this.audio.resume().catch(() => {});
      this.start();
    }

    leave() {
      if (!this.wanted) return;
      this.room.send({ t: "voice-leave" });
      this.end("");
    }

    async setMuted(muted) {
      this.muted = muted;
      if (muted) this.talkHeld = false;
      if (!this.wanted) return;
      this.report();
      await this.useMic();
      this.tellMuted();
    }

    get silent() {
      return this.holdToTalk ? !this.talkHeld : this.muted;
    }

    /** Holding V temporarily overrides mute. Release and window blur restore it. */
    setHoldToTalk(on, held) {
      const wasSilent = this.silent;
      this.holdToTalk = on;
      this.talkHeld = on && held;
      this.gate();
      if (!this.wanted || wasSilent === this.silent) return;
      this.useMic().then(() => this.tellMuted());
    }

    /** 0 is silent for this listener only, 1 is as sent. iPhones only support those two. */
    setVolume(id, volume) {
      this.volumes.set(id, Math.max(0, Math.min(1, volume)));
      const player = this.players.get(id);
      if (player) this.applyVolume(id, player);
    }

    // ---- Connecting ----

    back() {
      if (this.wanted) this.start();
    }

    pause() {
      if (!this.wanted) return;
      this.hangUp();
      this.set("joining");
    }

    async start() {
      this.hangUp();
      const attempt = ++this.attempt;
      this.set("joining");
      // May wait a long time for the player to answer the browser's question.
      await this.useMic();
      if (attempt !== this.attempt || !this.wanted) return;
      this.limit = setTimeout(() => this.again(attempt), VOICE_LIMIT_MS);
      this.room.send({ t: "voice-start", attempt });
    }

    again(attempt) {
      if (attempt !== this.attempt || !this.wanted) return;
      this.room.send({ t: "voice-leave" });
      this.hangUp();
      if (++this.tries >= VOICE_TRIES) return this.end("retry");
      this.set("joining");
      this.limit = setTimeout(() => this.start(), 500 * 2 ** this.tries);
    }

    receive(message) {
      if (message.attempt !== this.attempt || !this.wanted) return;
      if (message.t === "voice-gone") return this.unplug(message.id);
      if (message.t === "voice-failed") return message.code === "retry" ? this.again(message.attempt) : this.end(message.code);
      // One change to the call at a time, in the order they came.
      const attempt = this.attempt;
      this.work = this.work
        .then(() => attempt === this.attempt && this.wanted && this.negotiate(message))
        .catch((error) => {
          console.warn("[BaseGame] Voice setup failed", error);
          this.again(attempt);
        });
    }

    async negotiate(message) {
      const { attempt } = message;
      if (message.t === "voice-go") {
        const pc = new RTCPeerConnection({ iceServers: message.iceServers, bundlePolicy: "max-bundle" });
        this.pc = pc;
        pc.onconnectionstatechange = () => pc === this.pc && this.onConnection(pc, attempt);
        this.sender = pc.addTransceiver(this.currentTrack(), { direction: "sendonly" });
        await pc.setLocalDescription(await pc.createOffer());
        await iceGathered(pc);
        if (pc !== this.pc) return;
        this.room.send({ t: "voice-publish", attempt, sdp: pc.localDescription.sdp, mid: this.sender.mid, muted: this.silent });
      } else if (message.t === "voice-published") {
        await this.pc.setRemoteDescription({ type: "answer", sdp: smallOpus(message.sdp) });
      } else if (message.t === "voice-offer") {
        const pc = this.pc;
        await pc.setRemoteDescription({ type: "offer", sdp: message.sdp });
        await pc.setLocalDescription(await pc.createAnswer());
        if (pc !== this.pc) return;
        this.room.send({ t: "voice-answer", attempt, sdp: pc.localDescription.sdp });
        for (const { mid, id } of message.tracks) {
          const track = pc.getTransceivers().find((transceiver) => transceiver.mid === mid)?.receiver.track;
          if (track) this.plug(id, track);
        }
      }
    }

    onConnection(pc, attempt) {
      clearTimeout(this.lostTimer);
      if (pc.connectionState === "connected" && this.state !== "on") {
        clearTimeout(this.limit);
        this.tries = 0;
        this.room.send({ t: "voice-ready", attempt });
        this.set("on");
        this.tellMuted();
      } else if (pc.connectionState === "disconnected") {
        this.lostTimer = setTimeout(() => this.again(attempt), LOST_LIMIT_MS);
      } else if (pc.connectionState === "failed") {
        this.again(attempt);
      }
    }

    hangUp() {
      clearTimeout(this.limit);
      clearTimeout(this.lostTimer);
      this.attempt++;
      // A slow offer on the discarded connection must not block the new call.
      this.work = Promise.resolve();
      this.speaking = false;
      const pc = this.pc;
      this.pc = null;
      this.sender = null;
      pc?.close();
      for (const id of [...this.players.keys()]) this.unplug(id);
    }

    end(problem) {
      this.wanted = false;
      this.hangUp();
      this.closeMic();
      this.needTap(false);
      if (navigator.audioSession) navigator.audioSession.type = "auto";
      this.audio?.suspend().catch(() => {});
      this.set("off", problem);
    }

    set(state, problem = "") {
      this.state = state;
      this.report(problem);
    }

    report(problem = "") {
      this.room.onEvent({ t: "voice", state: this.state, muted: this.muted, problem });
    }

    tellMuted() {
      if (this.state === "on") this.room.send({ t: "mute", on: this.silent });
    }

    // ---- The microphone. Open only while it is on, so the browser's recording mark tells the truth. ----

    async useMic() {
      if (this.silent) {
        this.closeMic();
      } else if (!this.mic) {
        try {
          const audio = { echoCancellation: true, noiseSuppression: true, autoGainControl: true, channelCount: 1 };
          if (navigator.audioSession) navigator.audioSession.type = "play-and-record";
          const stream = await navigator.mediaDevices.getUserMedia({ audio });
          // The player may have muted or left while the browser was asking.
          if (this.silent || !this.wanted || this.mic) return stream.getTracks().forEach((track) => track.stop());
          this.mic = stream.getAudioTracks()[0];
          this.mic.onended = () => this.micLost();
          this.gate();
          this.listen(stream);
          this.room.onEvent({ t: "mic", ok: true });
        } catch (error) {
          console.warn("[BaseGame] No microphone:", error.name);
          return this.micLost();
        }
      }
      await this.sendTrack();
    }

    async sendTrack() {
      const sender = this.sender;
      if (!sender) return;
      try {
        await sender.sender.replaceTrack(this.currentTrack());
      } catch {
        // Staying "on" with a dead sender leaves everyone else hearing silence.
        if (sender === this.sender && this.wanted) this.again(this.attempt);
      }
    }

    /** Refused or unplugged: stay in voice and keep listening. */
    micLost() {
      this.muted = true;
      this.talkHeld = false;
      this.closeMic();
      this.sendTrack();
      this.report();
      // Last, so that the reason is what the player reads, not "You're muted".
      this.room.onEvent({ t: "mic", ok: false });
      this.tellMuted();
    }

    closeMic() {
      clearInterval(this.meter);
      this.meterSource?.disconnect();
      this.meterSource = null;
      this.boosted = null;
      this.setSpeaking(false);
      if (!this.mic) return;
      this.mic.onended = null;
      this.mic.stop();
      this.mic = null;
      if (navigator.audioSession) navigator.audioSession.type = "playback";
    }

    /**
     * While muted, silence is sent: Cloudflare throws away a track that sends nothing for 30 seconds.
     * It needs a source that plays zeros. With no source at all, Chrome sends no packets.
     */
    currentTrack() {
      if (!this.silence) {
        const output = this.audio.createMediaStreamDestination();
        const zeros = this.audio.createConstantSource();
        zeros.offset.value = 0;
        zeros.connect(output);
        zeros.start();
        this.silence = output.stream.getAudioTracks()[0];
      }
      if (!this.mic) return this.silence;
      return this.boosted && this.audio.state === "running" ? this.boosted : this.mic;
    }

    gate() {
      if (this.mic) this.mic.enabled = !this.silent;
    }

    listen(stream) {
      const analyser = this.audio.createAnalyser();
      analyser.fftSize = 1024;
      this.meterSource = this.audio.createMediaStreamSource(stream);
      this.meterSource.connect(analyser);
      this.boosted = this.boost(this.meterSource);
      const samples = new Float32Array(analyser.fftSize);
      let loudAt = -Infinity;
      this.meter = setInterval(() => {
        analyser.getFloatTimeDomainData(samples);
        const level = Math.sqrt(samples.reduce((sum, sample) => sum + sample * sample, 0) / samples.length);
        const now = performance.now();
        if (level > SPEAKING_LEVEL) loudAt = now;
        this.setSpeaking(now - loudAt < SPEAKING_HOLD_MS);
      }, 60);
    }

    /** A louder copy of the microphone. Not on iPhones and Safari, which have their own voice processing. */
    boost(source) {
      if (navigator.audioSession) return null;
      const gain = this.audio.createGain();
      gain.gain.value = MIC_BOOST;
      const limiter = this.audio.createDynamicsCompressor();
      limiter.threshold.value = -12;
      limiter.knee.value = 6;
      limiter.ratio.value = 12;
      const output = this.audio.createMediaStreamDestination();
      output.channelCount = 1;
      source.connect(gain).connect(limiter).connect(output);
      return output.stream.getAudioTracks()[0];
    }

    setSpeaking(on) {
      on = on && this.state === "on";
      if (on === !!this.speaking) return;
      this.speaking = on;
      this.room.send({ t: "speaking", on });
    }

    // ---- Everyone else's sound ----

    plug(id, track) {
      this.unplug(id);
      const player = document.createElement("audio");
      player.autoplay = true;
      player.setAttribute("playsinline", "");
      player.dataset.voice = id;
      player.srcObject = new MediaStream([track]);
      this.applyVolume(id, player);
      document.body.append(player);
      this.players.set(id, player);
      this.play(player);
    }

    unplug(id) {
      const player = this.players.get(id);
      if (!player) return;
      this.players.delete(id);
      player.srcObject = null;
      player.remove();
    }

    applyVolume(id, player) {
      const volume = this.volumes.get(id) ?? 1;
      player.volume = volume;
      player.muted = volume === 0;
    }

    play(player) {
      return player.play().catch((error) => {
        if (error.name === "NotAllowedError") this.needTap(true);
      });
    }

    needTap(needed) {
      if (needed === this.tapNeeded) return;
      this.tapNeeded = needed;
      const change = needed ? addEventListener : removeEventListener;
      for (const type of ["pointerup", "keydown"]) change(type, this.onTap, true);
      this.room.onEvent({ t: "tap", needed });
    }

    unblock() {
      this.needTap(false);
      this.audio?.resume().catch(() => {});
      for (const player of this.players.values()) this.play(player);
    }
  }

  // Some browsers block storage. Then a refresh simply makes a new guest.
  function recall(key) {
    try {
      return JSON.parse(sessionStorage.getItem(key) ?? "{}");
    } catch {
      return {};
    }
  }

  function remember(key, value) {
    try {
      sessionStorage.setItem(key, JSON.stringify(value));
    } catch {
      // Nothing to do.
    }
  }

  /** The server takes one complete offer, so wait until the browser has listed its addresses. */
  function iceGathered(pc) {
    return new Promise((resolve) => {
      if (pc.iceGatheringState === "complete") return resolve();
      setTimeout(resolve, ICE_LIMIT_MS);
      pc.addEventListener("icegatheringstatechange", () => pc.iceGatheringState === "complete" && resolve());
    });
  }

  /** Asks the browser to send voice at 32 kbps and almost nothing during silence. */
  function smallOpus(sdp) {
    const type = /a=rtpmap:(\d+) opus\/48000/i.exec(sdp)?.[1];
    if (!type) return sdp;
    const wish = "minptime=10;useinbandfec=1;usedtx=1;maxaveragebitrate=32000";
    const line = new RegExp(`a=fmtp:${type} .*`);
    if (line.test(sdp)) return sdp.replace(line, `a=fmtp:${type} ${wish}`);
    return sdp.replace(new RegExp(`(a=rtpmap:${type} .*\r\n)`), `$1a=fmtp:${type} ${wish}\r\n`);
  }

  window.BoardBoxRoom = Room;
})();
