package com.sakaynect.service;

import com.fasterxml.jackson.databind.ObjectMapper;
import com.sakaynect.live.RouteCatalog;
import com.sakaynect.repository.UserCorridorRideRepository;
import org.junit.jupiter.api.Test;
import org.springframework.jdbc.core.JdbcTemplate;

import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.Mockito.mock;

class TrafficServiceTest {
    private static final String AYALA = "SM City Lipa → Robinsons Lipa";

    @Test
    void trafficIsUnknownUntilTwoVehiclesMeasureIt() throws Exception {
        RouteCatalog routes = new RouteCatalog(new ObjectMapper());
        TrafficService t = new TrafficService(routes, mock(JdbcTemplate.class), mock(UserCorridorRideRepository.class));
        double[] on = routes.get(AYALA).points()[40];
        t.corridors("x").forEach(c -> assertEquals("UNKNOWN", c.level()));
        for (int i = 0; i < 20; i++) t.observe("A", on[0], on[1], 2.5);
        assertNull(t.liveSpeed(AYALA), "one slow jeepney is not traffic");
        t.observe("B", on[0], on[1], 2.5);
        var c = t.corridors("x").get(0);
        assertEquals("LIVE", c.source());
        assertEquals("HEAVY", c.level());
        assertEquals(2, c.vehicles());
        assertEquals("Lipa – Ibaan Road", TrafficService.corridorOf("Redemptorist Lipa → Ibaan Public Market"));
        assertEquals("SMOOTH", TrafficService.level(7));
        assertEquals("SEVERE", TrafficService.level(1));
    }
}
