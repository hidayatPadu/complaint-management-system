export function getSessionItem(key) {
    try {
        return window.sessionStorage.getItem(key);
    } catch {
        return null;
    }
}

export function setSessionItem(key, value) {
    try {
        window.sessionStorage.setItem(key, value);
    } catch {
        // Storan sesi mungkin disekat oleh pelayar (mod privasi ketat).
    }
}

export function removeSessionItem(key) {
    try {
        window.sessionStorage.removeItem(key);
    } catch {
        // Abaikan jika storan sesi tidak tersedia.
    }
}

export function createObjectUrl(bytes, contentType) {
    const blob = new Blob([bytes], { type: contentType || "application/octet-stream" });
    return URL.createObjectURL(blob);
}

export function revokeObjectUrl(url) {
    if (!url) {
        return;
    }

    try {
        URL.revokeObjectURL(url);
    } catch {
        // Abaikan jika URL sudah dibatalkan sebelum ini.
    }
}

