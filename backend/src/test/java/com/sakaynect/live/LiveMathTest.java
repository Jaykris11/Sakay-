package com.sakaynect.live;

import com.fasterxml.jackson.databind.ObjectMapper;
import org.junit.jupiter.api.Test;

import static org.junit.jupiter.api.Assertions.*;

class LiveMathTest {

    // 1 km east, then back along the same road
    private final RoutePath loop = new RoutePath(new double[][] { { 13.94, 121.15 }, { 13.94, 121.1593 }, { 13.94, 121.15 } });

    private LiveVehicle jeep() { return new LiveVehicle(1, "JEP-1", "JEEPNEY", "r", "Jeepney", 18, loop); }

    @Test
    void headingDecidesDirectionOnAnOutAndBackRoad() {
        assertTrue(loop.match(13.9401, 121.1540, 90.0, null).progress() < loop.length() / 2);
        assertTrue(loop.match(13.9401, 121.1540, 270.0, null).progress() > loop.length() / 2);
        assertNull(loop.match(13.95, 121.1540, 90.0, null), "1 km away is not on the route");
    }

    @Test
    void passingDistanceAccountsForDirection() {
        double toStop = loop.metersUntilPassing(200, 13.94, 121.1540);
        assertEquals(232, toStop, 10);
        double afterPassing = loop.metersUntilPassing(500, 13.94, 121.1540);
        assertTrue(afterPassing > 1000, "must go to the end and come back, was " + afterPassing);
        assertEquals(-1, loop.metersUntilPassing(200, 13.96, 121.1540));
    }

    @Test
    void vehicleGoesDelayedThenGoneInsteadOfLookingLive() {
        LiveVehicle v = jeep();
        v.move(13.94, 121.151, 8.0, 90.0, 0);
        assertFalse(v.expire(20_000));
        assertEquals("LIVE", v.view().status());
        assertFalse(v.expire(31_000));
        assertEquals("DELAYED", v.view().status());
        assertNull(v.approach(13.94, 121.155), "no ETA from an old position");
        assertTrue(v.expire(121_000));
        assertFalse(v.located());
    }

    @Test
    void stationaryVehicleBecomesParkedAndJumpsAreIgnored() {
        LiveVehicle v = jeep();
        for (int s = 0; s <= 190; s += 10) v.move(13.94, 121.151, 0.0, null, s * 1000L);
        assertEquals("PARKED", v.view().status());
        assertFalse(v.move(14.5, 121.0, 10.0, null, 192_000), "60 km in 2 seconds is not real");
        assertTrue(v.move(13.94, 121.1514, 6.0, 90.0, 200_000));
        assertEquals("LIVE", v.view().status());
    }

    @Test
    void bundledRoutesAreRoadGeometry() throws Exception {
        RouteCatalog catalog = new RouteCatalog(new ObjectMapper());
        assertEquals(5, catalog.all().size());
        catalog.all().values().forEach(r -> assertTrue(r.points().length > 100 && r.length() > 2000));
    }

    @Test
    void viewIsLimitedInSizeAndRejectsNonsense() {
        LiveClient.Area a = LiveClient.Area.of(-80, -170, 80, 170);
        assertFalse(a.contains(13.94, 121.15));
        assertNull(LiveClient.Area.of(Double.NaN, 1, 2, 3));
        assertNull(LiveClient.Area.of(5, 5, 4, 6));
    }
}
