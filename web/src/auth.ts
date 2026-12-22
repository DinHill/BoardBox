import type { Env } from "./env.ts";

const ISSUER = "https://player-auth.services.api.unity.com";
const KEYS_URL = ISSUER + "/.well-known/jwks.json";
const KEYS_LIFE_MS = 60 * 60_000;
const CLOCK_SLACK_S = 30;

type SigningKey = JsonWebKey & { kid?: string };
let cached: { at: number; keys: SigningKey[] } | null = null;

async function unityKeys(refresh: boolean): Promise<SigningKey[]> {
  if (!refresh && cached && Date.now() - cached.at < KEYS_LIFE_MS) return cached.keys;
  const response = await fetch(KEYS_URL);
  if (!response.ok) throw new Error("Unity's sign-in keys are not available: " + response.status);
  cached = { at: Date.now(), keys: ((await response.json()) as { keys: SigningKey[] }).keys };
  return cached.keys;
}

/** The player ID in a Unity sign-in token, or null when the token is not valid for this game. */
export async function playerFromToken(token: string, env: Env, getKeys = unityKeys): Promise<string | null> {
  try {
    const parts = token.split(".");
    if (parts.length !== 3 || !env.UNITY_PROJECT_ID) return null;
    const header = JSON.parse(text(parts[0])) as { alg?: string; kid?: string };
    if (header.alg !== "RS256") return null;

    // Unity changes its keys now and then: look again once before giving up.
    const byId = (key: SigningKey) => key.kid === header.kid;
    const jwk = (await getKeys(false)).find(byId) ?? (await getKeys(true)).find(byId);
    if (!jwk) return null;
    const algorithm = { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" };
    const key = await crypto.subtle.importKey("jwk", jwk, algorithm, false, ["verify"]);
    const signed = new TextEncoder().encode(parts[0] + "." + parts[1]);
    if (!(await crypto.subtle.verify(algorithm, key, bytes(parts[2]), signed))) return null;

    const claims = JSON.parse(text(parts[1])) as { iss?: string; sub?: string; exp?: number; nbf?: number; aud?: string | string[]; project_id?: string };
    const now = Date.now() / 1000;
    if (claims.iss !== ISSUER || !claims.sub) return null;
    if (!claims.exp || claims.exp < now - CLOCK_SLACK_S || (claims.nbf ?? 0) > now + CLOCK_SLACK_S) return null;
    const audience = Array.isArray(claims.aud) ? claims.aud : [claims.aud];
    const ours = claims.project_id === env.UNITY_PROJECT_ID || audience.includes("upid:" + env.UNITY_PROJECT_ID);
    return ours ? claims.sub : null;
  } catch {
    return null;
  }
}

function bytes(base64url: string): Uint8Array<ArrayBuffer> {
  return Uint8Array.from(atob(base64url.replace(/-/g, "+").replace(/_/g, "/")), (c) => c.charCodeAt(0));
}

function text(base64url: string): string {
  return new TextDecoder().decode(bytes(base64url));
}
