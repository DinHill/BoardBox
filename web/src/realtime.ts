import type { Env } from "./env.ts";

interface TrackResult {
  mid?: string;
  trackName?: string;
  sessionId?: string;
  errorCode?: string;
  errorDescription?: string;
}

interface ApiResult {
  sessionId?: string;
  sessionDescription?: { type: string; sdp: string };
  tracks?: TrackResult[];
  errorCode?: string;
  errorDescription?: string;
}

/** One track another player sends: their voice session and the track's name in it. */
export interface Source {
  id: string;
  session: string;
}

/** Every player sends one track with this name. */
const TRACK = "voice";

/**
 * Cloudflare Realtime, which forwards the sound. Only the room server talks to it, so the key stays here and
 * browsers cannot pick other rooms' calls. Do one thing at a time per session: see the queue in room.ts.
 */
export class Realtime {
  constructor(private readonly env: Env) {}

  get isSetUp(): boolean {
    return !!this.env.REALTIME_APP_ID && !!this.env.REALTIME_APP_SECRET;
  }

  /** Opens a session and publishes the player's microphone from the browser's offer. */
  async publish(sdp: string, mid: string): Promise<{ session: string; sdp: string }> {
    const session = (await this.call("POST", "/sessions/new")).sessionId;
    if (!session) throw new Error("No session ID");
    const result = await this.call("POST", `/sessions/${session}/tracks/new`, {
      sessionDescription: { type: "offer", sdp },
      tracks: [{ location: "local", mid, trackName: TRACK }],
    });
    const failed = result.tracks?.find((track) => track.errorCode);
    if (failed || !result.sessionDescription) throw new Error("Publish failed: " + (failed?.errorCode ?? "no answer"));
    return { session, sdp: result.sessionDescription.sdp };
  }

  /** Adds other players' tracks to a session. The browser must answer the returned offer. */
  async subscribe(session: string, sources: Source[]): Promise<{ sdp: string | null; tracks: { id: string; mid: string }[] }> {
    const result = await this.call("POST", `/sessions/${session}/tracks/new`, {
      tracks: sources.map((source) => ({ location: "remote", sessionId: source.session, trackName: TRACK })),
    });
    const tracks: { id: string; mid: string }[] = [];
    result.tracks?.forEach((track, index) => {
      const source = sources.find((s) => s.session === track.sessionId) ?? sources[index];
      if (!track.errorCode && track.mid && source) tracks.push({ id: source.id, mid: track.mid });
    });
    return { sdp: result.sessionDescription?.sdp ?? null, tracks };
  }

  async answer(session: string, sdp: string): Promise<void> {
    await this.call("PUT", `/sessions/${session}/renegotiate`, { sessionDescription: { type: "answer", sdp } });
  }

  /** Stops sending tracks to a session, without a new offer. */
  async close(session: string, mids: string[]): Promise<void> {
    await this.call("PUT", `/sessions/${session}/tracks/close`, { tracks: mids.map((mid) => ({ mid })), force: true });
  }

  /** How browsers find a way through their network. With a TURN key, strict networks work too. */
  async iceServers(): Promise<unknown[]> {
    const basic = [{ urls: "stun:stun.cloudflare.com:3478" }];
    const { TURN_KEY_ID, TURN_KEY_SECRET, REALTIME_URL } = this.env;
    if (!TURN_KEY_ID || !TURN_KEY_SECRET) return basic;
    try {
      const response = await fetch(`${REALTIME_URL}/turn/keys/${TURN_KEY_ID}/credentials/generate-ice-servers`, {
        method: "POST",
        headers: { Authorization: "Bearer " + TURN_KEY_SECRET, "Content-Type": "application/json" },
        body: JSON.stringify({ ttl: 6 * 60 * 60 }),
      });
      if (!response.ok) return basic;
      const { iceServers } = (await response.json()) as { iceServers?: unknown };
      return Array.isArray(iceServers) ? iceServers : iceServers ? [iceServers] : basic;
    } catch {
      return basic;
    }
  }

  private async call(method: string, path: string, body?: unknown): Promise<ApiResult> {
    const response = await fetch(`${this.env.REALTIME_URL}/apps/${this.env.REALTIME_APP_ID}${path}`, {
      method,
      headers: { Authorization: "Bearer " + this.env.REALTIME_APP_SECRET, "Content-Type": "application/json" },
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: AbortSignal.timeout(10_000),
    });
    const result = (await response.json().catch(() => ({}))) as ApiResult;
    if (!response.ok || result.errorCode) {
      throw new Error(`Realtime ${path.split("/").pop()}: ${response.status} ${result.errorCode ?? ""} ${result.errorDescription ?? ""}`);
    }
    return result;
  }
}
