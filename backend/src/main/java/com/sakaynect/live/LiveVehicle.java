package com.sakaynect.live;

/** One vehicle whose driver is online. Built only from GPS fixes the driver's phone sent. */
public final class LiveVehicle {

    public static final long DELAYED_MS = 30_000;
    public static final long GONE_MS = 120_000;
    private static final long PARKED_MS = 180_000;
    private static final double START_MPS = 5;

    public final long driverId;
    public final String plate, type, route, label;
    public final int capacity;
    private final RoutePath path;

    private boolean located, matched;
    private double rawLat, rawLng, lat, lng, speed, averageSpeed = START_MPS;
    private Double heading, progress;
    private double anchorLat, anchorLng;
    private long at, anchorAt;
    private String status = "LIVE";
    private Integer passengers;   // null until the driver counts, so nobody sees a made-up "empty"
    private Long passengersAt;
    private volatile long version;

    LiveVehicle(long driverId, String plate, String type, String route, String label, int capacity, RoutePath path) {
        this.driverId = driverId;
        this.plate = plate;
        this.type = type;
        this.route = route;
        this.label = label;
        this.capacity = capacity;
        this.path = path;
    }

    public record View(String plate, String type, String route, String label, int capacity, Integer passengers, Long passengersAt, String status,
                       double lat, double lng, Double heading, int kph, boolean onRoute, long at) {}

    /** Returns false when the fix is an impossible jump and was ignored. */
    synchronized boolean move(double newLat, double newLng, Double deviceSpeed, Double deviceHeading, long now) {
        double dt = located ? Math.max(0.5, (now - at) / 1000.0) : 0;
        double moved = located ? Geo.meters(rawLat, rawLng, newLat, newLng) : 0;
        if (located && dt < 30 && moved / dt > 50) return false;

        speed = deviceSpeed != null ? deviceSpeed : (dt > 0 ? moved / dt : 0);
        if (dt > 0) averageSpeed += (speed - averageSpeed) * (1 - Math.exp(-Math.min(dt, 30) / 120));
        if (deviceHeading != null && speed > 1.5) heading = deviceHeading;
        else if (moved > 8) heading = Geo.bearing(rawLat, rawLng, newLat, newLng);

        RoutePath.Match m = path == null ? null : path.match(newLat, newLng, heading, dt < 60 ? progress : null);
        matched = m != null;
        progress = matched ? m.progress() : null;
        lat = matched ? m.lat() : newLat;
        lng = matched ? m.lng() : newLng;
        if (matched && heading != null && Geo.angleDiff(heading, m.bearing()) <= 60) heading = m.bearing();

        if (!located || Geo.meters(anchorLat, anchorLng, newLat, newLng) > 30) {
            anchorLat = newLat;
            anchorLng = newLng;
            anchorAt = now;
        }
        rawLat = newLat;
        rawLng = newLng;
        at = now;
        located = true;
        status = now - anchorAt > PARKED_MS ? "PARKED" : "LIVE";
        version++;
        return true;
    }

    /** Downgrades a silent vehicle. Returns true once it is too old to show at all. */
    synchronized boolean expire(long now) {
        if (!located) return false;
        if (now - at > GONE_MS) { located = false; progress = null; version++; return true; }
        if (now - at > DELAYED_MS && !"DELAYED".equals(status)) { status = "DELAYED"; version++; }
        return false;
    }

    /** The driver's own count. Returns false for a number the vehicle cannot hold. */
    synchronized boolean count(int n, long now) {
        if (n < 0 || n > capacity) return false;
        passengers = n;
        passengersAt = now;
        version++;
        return true;
    }

    synchronized Integer passengers() { return passengers; }
    synchronized boolean located() { return located; }
    synchronized boolean fresh() { return located && !"DELAYED".equals(status); }
    synchronized boolean moving() { return located && "LIVE".equals(status); }
    synchronized double lat() { return lat; }
    synchronized double lng() { return lng; }
    synchronized double speed() { return speed; }
    long version() { return version; }

    synchronized View view() {
        return new View(plate, type, route, label, capacity, passengers, passengersAt, status, round(lat), round(lng),
                heading == null ? null : (double) Math.round(heading), (int) Math.round(speed * 3.6), matched, at);
    }

    /** {meters, averageSpeed} until this vehicle next passes the point; null when that cannot be known. */
    synchronized double[] approach(double toLat, double toLng) {
        if (!located || !"LIVE".equals(status) || progress == null || heading == null) return null;
        double meters = path.metersUntilPassing(progress, toLat, toLng);
        return meters < 0 ? null : new double[] { meters, averageSpeed };
    }

    private static double round(double v) { return Math.round(v * 1e6) / 1e6; }
}
