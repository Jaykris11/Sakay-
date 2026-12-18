package com.sakaynect.service;

import org.springframework.stereotype.Component;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/**
 * In-memory hub for the optional notification features (beacons, waves, Para Po, seat holds,
 * Kumpare pings, Arkila lobbies). Nothing here touches the database or the existing transit flow.
 */
@Component
public class NotifyHub {

    public static class Presence {
        public String email, name, route, dest, groupTag, wavePlate;
        public double lat, lng;
        public long ts, waveTs;
    }

    public static class Para {
        public long id;
        public String email, name, plate;
        public double lat, lng, distM = -1, minDist = Double.MAX_VALUE;
        public long createdMs, droppedMs;
        public String status = "SENT";
    }

    public static class Hold {
        public long id;
        public String plate, byEmail, byName, forEmail, forName;
        public long expiresMs;
    }

    public static class Ping {
        public long id;
        public String fromName, plate, route, preset;
        public double lat, lng;
        public long ts;
    }

    public static class Member {
        public String email, name;
        public boolean paid, host;
    }

    public static class Lobby {
        public long rentalId;
        public String hostEmail;
        public final Map<String, Member> members = new LinkedHashMap<>();
    }

    private final Map<String, Presence> presence = new LinkedHashMap<>();
    private final List<Para> paras = new ArrayList<>();
    private final List<Hold> holds = new ArrayList<>();
    private final List<Ping> pings = new ArrayList<>();
    private final Map<Long, Lobby> lobbies = new LinkedHashMap<>();

    /** Review kept in memory only when the database table is not available (fallback). */
    public static class MemReview {
        public long id;
        public String plate, name, tags, comment;
        public int stars;
        public long createdMs;
    }
    private final List<MemReview> memReviews = new ArrayList<>();

    public synchronized void addMemReview(String plate, String name, int stars, String tags, String comment) {
        MemReview r = new MemReview();
        r.id = 1_000_000_000L + (++seq); r.plate = plate; r.name = name; r.stars = stars; r.tags = tags; r.comment = comment; r.createdMs = now();
        memReviews.add(r);
    }

    public synchronized List<MemReview> allMemReviews() { return new ArrayList<>(memReviews); }

    public synchronized List<MemReview> memReviewsFor(String plate) {
        List<MemReview> out = new ArrayList<>();
        for (MemReview r : memReviews) if (r.plate.equalsIgnoreCase(plate)) out.add(r);
        java.util.Collections.reverse(out);
        return out;
    }
    private long seq = 0;

    private static long now() { return System.currentTimeMillis(); }
    private static String key(String email) { return email == null ? "" : email.trim().toLowerCase(); }

    // ---------- Presence / waves ----------
    public synchronized void upsertPresence(String email, String name, double lat, double lng, String route, String dest, String tag) {
        Presence p = presence.computeIfAbsent(key(email), k -> new Presence());
        p.email = key(email); p.name = name; p.lat = lat; p.lng = lng; p.route = route; p.dest = dest; p.groupTag = tag; p.ts = now();
    }

    public synchronized void wave(String email, String plate) {
        Presence p = presence.get(key(email));
        if (p == null) return;
        p.wavePlate = plate; p.waveTs = now();
    }

    public synchronized List<Presence> presenceSnapshot() {
        long cutoff = now() - 90_000;
        presence.values().removeIf(p -> p.ts < cutoff);
        return new ArrayList<>(presence.values());
    }

    /** Commuters currently waving at this plate (last 60 s). */
    public synchronized List<Presence> wavesFor(String plate) {
        long cutoff = now() - 60_000;
        List<Presence> out = new ArrayList<>();
        for (Presence p : presence.values())
            if (p.wavePlate != null && p.wavePlate.equalsIgnoreCase(plate) && p.waveTs >= cutoff) out.add(p);
        return out;
    }

    /** The commuter got picked up: they are no longer "waiting". */
    public synchronized void consumeWave(String email) {
        presence.remove(key(email));
    }

    // ---------- Para Po ----------
    public synchronized Para createPara(String email, String name, String plate, double lat, double lng) {
        paras.removeIf(p -> p.email.equals(key(email)) && "SENT".equals(p.status));
        Para p = new Para();
        p.id = ++seq; p.email = key(email); p.name = name; p.plate = plate; p.lat = lat; p.lng = lng; p.createdMs = now();
        paras.add(p);
        return p;
    }

    public synchronized List<Para> activeParas() {
        List<Para> out = new ArrayList<>();
        for (Para p : paras) if ("SENT".equals(p.status)) out.add(p);
        return out;
    }

    public synchronized void updateParaDist(long id, double d) {
        for (Para p : paras) if (p.id == id) { p.distM = d; p.minDist = Math.min(p.minDist, d); }
    }

    public synchronized void markDropped(long id) {
        for (Para p : paras) if (p.id == id) { p.status = "DROPPED"; p.droppedMs = now(); }
    }

    /** Latest Para of a commuter (kept for 25 s after the drop so the "Salamat" message can show). */
    public synchronized Para paraOf(String email) {
        long cutoff = now() - 25_000;
        paras.removeIf(p -> "DROPPED".equals(p.status) && p.droppedMs < cutoff);
        Para best = null;
        for (Para p : paras) if (p.email.equals(key(email))) best = p;
        return best;
    }

    public synchronized List<Para> parasForPlate(String plate) {
        List<Para> out = new ArrayList<>();
        for (Para p : paras) if ("SENT".equals(p.status) && p.plate.equalsIgnoreCase(plate)) out.add(p);
        return out;
    }

    // ---------- Seat holds ----------
    public synchronized Hold addHold(String byEmail, String byName, String forEmail, String forName, String plate) {
        holds.removeIf(h -> h.forEmail.equals(key(forEmail)) && h.plate.equalsIgnoreCase(plate));
        Hold h = new Hold();
        h.id = ++seq; h.plate = plate; h.byEmail = key(byEmail); h.byName = byName; h.forEmail = key(forEmail); h.forName = forName;
        h.expiresMs = now() + 3 * 60_000L;
        holds.add(h);
        return h;
    }

    public synchronized List<Hold> holdsSnapshot() {
        long n = now();
        holds.removeIf(h -> h.expiresMs < n);
        return new ArrayList<>(holds);
    }

    public synchronized void removeHold(long id) { holds.removeIf(h -> h.id == id); }

    // ---------- Kumpare pings ----------
    public synchronized Ping addPing(String fromName, String plate, String route, String preset, double lat, double lng) {
        Ping p = new Ping();
        p.id = ++seq; p.fromName = fromName; p.plate = plate; p.route = route; p.preset = preset; p.lat = lat; p.lng = lng; p.ts = now();
        pings.add(p);
        long cutoff = now() - 120_000;
        pings.removeIf(x -> x.ts < cutoff);
        return p;
    }

    public synchronized List<Ping> pingsSnapshot() {
        long cutoff = now() - 60_000;
        pings.removeIf(x -> x.ts < cutoff);
        return new ArrayList<>(pings);
    }

    // ---------- Arkila lobbies ----------
    public synchronized Lobby lobbyForHost(long rentalId, String hostEmail, String hostName) {
        return lobbies.computeIfAbsent(rentalId, id -> {
            Lobby l = new Lobby();
            l.rentalId = id; l.hostEmail = key(hostEmail);
            Member m = new Member();
            m.email = key(hostEmail); m.name = hostName; m.host = true;
            l.members.put(m.email, m);
            return l;
        });
    }

    public synchronized Lobby getLobby(long rentalId) { return lobbies.get(rentalId); }

    public synchronized Lobby lobbyOfMember(String email) {
        for (Lobby l : lobbies.values()) if (l.members.containsKey(key(email))) return l;
        return null;
    }

    public synchronized List<Lobby> lobbiesSnapshot() { return new ArrayList<>(lobbies.values()); }

    public synchronized void removeLobby(long rentalId) { lobbies.remove(rentalId); }

    public synchronized boolean join(long rentalId, String email, String name) {
        Lobby l = lobbies.get(rentalId);
        if (l == null || l.members.containsKey(key(email))) return false;
        Lobby other = lobbyOfMember(email);
        if (other != null) other.members.remove(key(email));
        Member m = new Member();
        m.email = key(email); m.name = name;
        l.members.put(m.email, m);
        return true;
    }

    public synchronized boolean leave(long rentalId, String email) {
        Lobby l = lobbies.get(rentalId);
        if (l == null) return false;
        Member m = l.members.get(key(email));
        if (m == null || m.host) return false;
        l.members.remove(key(email));
        return true;
    }

    public synchronized boolean paid(long rentalId, String email) {
        Lobby l = lobbies.get(rentalId);
        if (l == null) return false;
        Member m = l.members.get(key(email));
        if (m == null) return false;
        m.paid = true;
        return true;
    }
}
