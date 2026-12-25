package com.sakaynect.live;

/** A route as a closed out-and-back loop on real roads, with GPS matching and distance along it. */
public final class RoutePath {

    static final double MATCH_METERS = 40;
    private static final double MAX_STOP_METERS = 400;

    public record Match(double lat, double lng, double bearing, double progress, double offRoad) {}

    private final double[][] pts;
    private final double[] cum;

    public RoutePath(double[][] pts) {
        this.pts = pts;
        cum = new double[pts.length];
        for (int i = 1; i < pts.length; i++) {
            cum[i] = cum[i - 1] + Geo.meters(pts[i - 1][0], pts[i - 1][1], pts[i][0], pts[i][1]);
        }
    }

    public double[][] points() { return pts; }
    public double length() { return cum[cum.length - 1]; }

    private Match project(int i, double lat, double lng) {
        double k = Math.cos(Math.toRadians(lat));
        double ax = pts[i][1] * k, ay = pts[i][0], bx = pts[i + 1][1] * k, by = pts[i + 1][0];
        double dx = bx - ax, dy = by - ay, len2 = dx * dx + dy * dy;
        double t = len2 == 0 ? 0 : Math.max(0, Math.min(1, ((lng * k - ax) * dx + (lat - ay) * dy) / len2));
        double pLat = ay + t * dy, pLng = (ax + t * dx) / k;
        return new Match(pLat, pLng, Geo.bearing(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1]),
                cum[i] + t * (cum[i + 1] - cum[i]), Geo.meters(lat, lng, pLat, pLng));
    }

    public double distanceTo(double lat, double lng) {
        double best = Double.MAX_VALUE;
        for (int i = 0; i < pts.length - 1; i++) best = Math.min(best, project(i, lat, lng).offRoad());
        return best;
    }

    /**
     * Snaps a fix to the road. The loop covers most roads twice (out and back), so heading and the
     * previous progress decide which direction the vehicle is on. Returns null when it is off the route.
     */
    public Match match(double lat, double lng, Double heading, Double previous) {
        Match best = null;
        double bestScore = Double.MAX_VALUE;
        for (int i = 0; i < pts.length - 1; i++) {
            if (cum[i + 1] == cum[i]) continue;
            Match m = project(i, lat, lng);
            if (m.offRoad() > MATCH_METERS) continue;
            double score = m.offRoad();
            if (heading != null && Geo.angleDiff(heading, m.bearing()) > 60) score += 60;
            if (previous != null) {
                double ahead = (m.progress() - previous + length()) % length();
                if (ahead > 400 && ahead < length() - 60) score += 30;
            }
            if (score < bestScore) { bestScore = score; best = m; }
        }
        return best;
    }

    /** Meters from `progress` to the next time the loop passes the given point, or -1 if the route is not nearby. */
    public double metersUntilPassing(double progress, double lat, double lng) {
        double closest = distanceTo(lat, lng);
        if (closest > MAX_STOP_METERS) return -1;
        double best = Double.MAX_VALUE;
        for (int i = 0; i < pts.length - 1; i++) {
            Match m = project(i, lat, lng);
            if (m.offRoad() <= closest + 15) best = Math.min(best, (m.progress() - progress + length()) % length());
        }
        return best;
    }
}
