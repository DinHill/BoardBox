// A small stand-in for Cloudflare Realtime, so voice works on one PC with no account and no internet.
// It answers the few calls src/realtime.ts makes and forwards the sound between browsers.
import { createServer } from "node:http";
import { randomUUID } from "node:crypto";
import { MediaStreamTrack, RTCPeerConnection } from "werift";

/** Starts it on any free port. Returns { url, close }. */
export async function startLocalRealtime() {
  /** Session ID to { pc, sources: Map(trackName, track), forwards: Map(mid, stop) } */
  const sessions = new Map();

  const routes = {
    "POST /sessions/new": () => {
      const id = randomUUID();
      const pc = new RTCPeerConnection({ iceServers: [], bundlePolicy: "max-bundle" });
      sessions.set(id, { pc, sources: new Map(), forwards: new Map() });
      pc.connectionStateChange.subscribe((state) => {
        if (state !== "closed" && state !== "failed" && state !== "disconnected") return;
        for (const stop of sessions.get(id)?.forwards.values() ?? []) stop();
        sessions.delete(id);
        if (state !== "closed") void pc.close();
      });
      return { sessionId: id };
    },

    "POST /tracks/new": async (session, body) => {
      if (body.sessionDescription) {
        await session.pc.setRemoteDescription(body.sessionDescription);
        for (const { mid, trackName } of body.tracks) {
          const transceiver = session.pc.getTransceivers().find((t) => t.mid === mid);
          session.sources.set(trackName, transceiver.receiver.track);
        }
        await session.pc.setLocalDescription(await session.pc.createAnswer());
        return { sessionDescription: describe(session.pc), tracks: body.tracks };
      }

      const added = [];
      const tracks = [];
      for (const { sessionId, trackName } of body.tracks) {
        const source = sessions.get(sessionId)?.sources.get(trackName);
        if (!source) {
          tracks.push({ sessionId, trackName, errorCode: "not_found_track_error" });
          continue;
        }
        const copy = new MediaStreamTrack({ kind: "audio" });
        const transceiver = session.pc.addTransceiver(copy, { direction: "sendonly" });
        const { unSubscribe } = source.onReceiveRtp.subscribe((packet) => copy.writeRtp(packet.clone()));
        added.push({ sessionId, trackName, transceiver, unSubscribe });
      }
      if (added.length === 0) return { tracks };
      await session.pc.setLocalDescription(await session.pc.createOffer());
      for (const { sessionId, trackName, transceiver, unSubscribe } of added) {
        session.forwards.set(transceiver.mid, unSubscribe);
        tracks.push({ sessionId, trackName, mid: transceiver.mid });
      }
      return { requiresImmediateRenegotiation: true, sessionDescription: describe(session.pc), tracks };
    },

    "PUT /renegotiate": async (session, body) => {
      await session.pc.setRemoteDescription(body.sessionDescription);
      return {};
    },

    "PUT /tracks/close": (session, body) => {
      for (const { mid } of body.tracks) {
        session.forwards.get(mid)?.();
        session.forwards.delete(mid);
      }
      return { tracks: body.tracks };
    },
  };

  const server = createServer(async (request, response) => {
    const reply = (status, body) => response.writeHead(status, { "Content-Type": "application/json" }).end(JSON.stringify(body));
    try {
      const chunks = [];
      for await (const chunk of request) chunks.push(chunk);
      const body = chunks.length > 0 ? JSON.parse(Buffer.concat(chunks).toString()) : {};
      const [, id, action] = /^\/v1\/apps\/[^/]+\/sessions\/([^/]+)(\/.+)?$/.exec(request.url) ?? [];
      const isNew = id === "new";
      const session = sessions.get(id);
      const route = routes[`${request.method} ${isNew ? "/sessions/new" : action}`];
      if (!route) return reply(404, { errorCode: "not_found" });
      if (!isNew && !session) return reply(410, { errorCode: "session_error", errorDescription: "Session is gone" });
      reply(200, await route(session, body));
    } catch (error) {
      console.error("Local voice service:", error);
      reply(500, { errorCode: "internal_error", errorDescription: String(error) });
    }
  });
  await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));

  return {
    url: `http://127.0.0.1:${server.address().port}/v1`,
    async close() {
      server.close();
      server.closeAllConnections();
      await Promise.all([...sessions.values()].map((session) => session.pc.close()));
    },
  };
}

function describe(pc) {
  const { type, sdp } = pc.localDescription;
  return { type, sdp };
}
