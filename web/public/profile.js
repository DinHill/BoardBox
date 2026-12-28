// Unity loads PlayerPrefs from IDBFS before the first scene. Copy only this game's
// previous preference file, on this origin, before the new player mounts the DB.
async function restoreBoardBoxProfile() {
  if (location.pathname !== "/") return;
  let db;
  try {
    db = await new Promise((resolve, reject) => {
      const open = indexedDB.open("/idbfs");
      // First visit. Leave database creation and schema selection to Unity.
      open.onupgradeneeded = () => open.transaction.abort();
      open.onerror = () => open.error.name === "AbortError" ? resolve(null) : reject(open.error);
      open.onsuccess = () => resolve(open.result);
    });
    if (!db?.objectStoreNames.contains("FILE_DATA")) return;
    const response = await fetch("/api/profile-paths", { signal: AbortSignal.timeout?.(10000) });
    if (!response.ok) throw Error("Profile paths unavailable");
    const [oldDir, newDir] = await response.json();
    window.boardBoxLegacyPrefs = oldDir + "/PlayerPrefs";
    await new Promise((resolve, reject) => {
      // Serialize concurrent tabs. Even an empty root directory counts as migrated
      // so Forget me cannot bring the old nickname back.
      const transaction = db.transaction("FILE_DATA", "readwrite");
      transaction.oncomplete = resolve;
      transaction.onabort = () => reject(transaction.error);
      const files = transaction.objectStore("FILE_DATA");
      const directory = files.get(oldDir);
      const prefs = files.get(oldDir + "/PlayerPrefs");
      const existing = files.get(newDir);
      const current = files.get(newDir + "/PlayerPrefs");
      current.onsuccess = () => {
        if (existing.result || current.result || !directory.result || !prefs.result) return;
        files.add(directory.result, newDir);
        files.add(prefs.result, newDir + "/PlayerPrefs");
      };
    });
  } catch (error) {
    console.warn("Could not restore the previous Board Box profile", error);
    // Do not initialize an empty root profile after a temporary network failure.
    if (db) return false;
  } finally {
    db?.close();
  }
}
