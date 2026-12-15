package com.sakaynect.service;

/**
 * Standard per-passenger fares (editable estimates, modelled on PH regular fares:
 * jeepney P13 first 4 km + P1.80/km, ordinary bus P13 first 5 km + P2.25/km,
 * tricycle P15 first 2 km + P5/km). Change the numbers here to match your LGU/LTFRB rate.
 */
public final class FareCalculator {
    private FareCalculator() {}

    public static int perPassenger(String vehicleType, double km) {
        String t = vehicleType == null ? "JEEPNEY" : vehicleType.toUpperCase();
        double fare;
        switch (t) {
            case "BUS" -> fare = 13 + Math.max(0, km - 5) * 2.25;
            case "TRICYCLE" -> fare = 15 + Math.max(0, km - 2) * 5.0;
            default -> fare = 13 + Math.max(0, km - 4) * 1.80;
        }
        return (int) Math.round(fare);
    }
}
