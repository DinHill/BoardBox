# Board Box 0.0.1: Foundation

Status: [ ] to do, [~] in progress, [x] done. Branch `version/0.0.1`. Design: the GDD Google Doc (sections 5, 6, 8, 9).

Goal: two people on two devices open the site, meet in a room by code or link, chat and talk. No game yet.

## 1. Setup
- [x] Research: networking, voice, hosting, board game rules and names (GDD section 10, 2026-12-22)
- [x] Packages: Netcode for GameObjects 2.14.0, Multiplayer Services 2.6.0, Authentication 3.9.1, Vivox 16.13.0,
      Multiplayer Play Mode 3.0.0 (built into 6.6), Multiplayer Tools 2.2.13, 2D Sprite; unused 3D modules removed
      (owner, 2026-12-22). Headless import and compile clean
- [x] Web build: `WebBuild` (Tools > BaseGame > Build Web), `commands.build` targets Web, product name Board Box
- [ ] Owner: link the project to a Unity Cloud project (Edit > Project Settings > Services) and turn on Vivox in the dashboard
- [ ] First web build runs in a local browser

## 2. Voice test first (the biggest risk)
- [ ] Spike: two tabs join one Vivox channel; test on Android Chrome, iOS Safari and desktop Chrome over HTTPS
- [ ] Decide from the result: Vivox as planned, or another voice option

## 3. Rooms
- [ ] Anonymous sign-in with one profile per browser tab
- [ ] Home screen: nickname, colour, Create room, Join by code
- [ ] Create a room: Sessions with Relay over WSS, 6-letter code, share link
- [ ] Join by code and by link (the site address with the code)
- [ ] Room screen: seats, ready marks, leave, host start (no game yet)
- [ ] Host leaves: host migration keeps the room
- [ ] Multiplayer Play Mode set up for 2 to 4 players in the Editor

## 4. Chat and voice
- [ ] Text chat over the game's connection, with quick reactions
- [ ] Voice: mic button (asks permission on first tap), mute, mute each player

## 5. Deploy to the website
- [ ] Owner: choose the domain and the host (proposal: Cloudflare Pages; Netlify fallback)
- [ ] GitHub Actions: test, build web, deploy on push to main
- [ ] Check the live site on a phone: load size, HTTPS microphone, a room link opens the room

## 6. Close 0.0.1
- [ ] Tests pass, screenshots in `production/qa/evidence/`, GDD version history, CHANGELOG, README
- [ ] Merge `version/0.0.1` into `main`
