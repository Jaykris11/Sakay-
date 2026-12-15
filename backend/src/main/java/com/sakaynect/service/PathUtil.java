package com.sakaynect.service;

/** Small geo helpers shared by the simulation and the API. */
public final class PathUtil {
    private PathUtil() {}

    public static double meters(double lat1, double lng1, double lat2, double lng2) {
        double r = 6371000.0;
        double dLat = Math.toRadians(lat2 - lat1);
        double dLng = Math.toRadians(lng2 - lng1);
        double a = Math.sin(dLat / 2) * Math.sin(dLat / 2)
                + Math.cos(Math.toRadians(lat1)) * Math.cos(Math.toRadians(lat2))
                * Math.sin(dLng / 2) * Math.sin(dLng / 2);
        return 2 * r * Math.asin(Math.min(1, Math.sqrt(a)));
    }

    public static double lengthMeters(double[][] pts) {
        double sum = 0;
        for (int i = 1; i < pts.length; i++) sum += meters(pts[i - 1][0], pts[i - 1][1], pts[i][0], pts[i][1]);
        return sum;
    }

    /** Meters left if the vehicle is at (lat,lng) and the last point it reached is pts[idx]; wraps for loops. */
    public static double remainingMeters(double[][] pts, int idx, double lat, double lng, boolean loop) {
        if (pts.length < 2) return 0;
        int next = idx + 1;
        if (next >= pts.length) {
            if (!loop) return 0;
            next = 0;
        }
        double sum = meters(lat, lng, pts[next][0], pts[next][1]);
        for (int i = next; i < pts.length - 1; i++) sum += meters(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1]);
        return sum;
    }

    public static int nearestIndex(double[][] pts, double lat, double lng) {
        int best = 0;
        double bestD = Double.MAX_VALUE;
        for (int i = 0; i < pts.length; i++) {
            double d = meters(lat, lng, pts[i][0], pts[i][1]);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }
}
