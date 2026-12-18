package com.sakaynect.service;

import org.springframework.stereotype.Component;

import java.util.HashMap;
import java.util.HashSet;
import java.util.Map;
import java.util.Set;

/** In-memory per-vehicle ride stats (boarded count, last boarding event, which stops we are inside). */
@Component
public class TripTracker {

    public static class Stats {
        public int boarded = 0;
        public int eventSeq = 0;
        public String eventStop = "";
        public int eventCount = 0;
        public boolean needsSnap = true;
        public int routeVersion = -1;
        public boolean wasRenting = false;
        public boolean outOfToda = false;
        public int shiftEarned = 0;
        public final Set<Long> insideStops = new HashSet<>();
    }

    private final Map<String, Stats> byPlate = new HashMap<>();
    private final Map<String, String> aboard = new HashMap<>();   // commuter email -> vehicle plate

    public synchronized void board(String email, String plate) {
        if (email == null || plate == null) return;
        aboard.put(email.trim().toLowerCase(), plate.trim().toUpperCase());
    }

    public synchronized void leave(String email) {
        if (email != null) aboard.remove(email.trim().toLowerCase());
    }

    /** How many commuters tapped "Ride this vehicle" on this plate. */
    public synchronized int countAboard(String plate) {
        if (plate == null) return 0;
        int n = 0;
        for (String p : aboard.values()) if (p.equalsIgnoreCase(plate)) n++;
        return n;
    }

    public synchronized String boardedPlate(String email) {
        return email == null ? null : aboard.get(email.trim().toLowerCase());
    }

    public synchronized Stats get(String plate) {
        return byPlate.computeIfAbsent(plate.toUpperCase(), k -> new Stats());
    }

    public synchronized void startRide(String plate) {
        Stats s = get(plate);
        s.boarded = 0;
        s.needsSnap = true;
        s.insideStops.clear();
    }

    public synchronized void stopRide(String plate) {
        Stats s = get(plate);
        s.insideStops.clear();
    }

    public synchronized void addBoarded(String plate, int count, String stopName, int farePerPax) {
        addBoarded(plate, count, stopName);
        if (count > 0) get(plate).shiftEarned += count * farePerPax;
    }

    public synchronized void addBoarded(String plate, int count, String stopName) {
        if (count <= 0) return;
        Stats s = get(plate);
        s.boarded += count;
        s.eventSeq++;
        s.eventStop = stopName;
        s.eventCount = count;
    }
}
