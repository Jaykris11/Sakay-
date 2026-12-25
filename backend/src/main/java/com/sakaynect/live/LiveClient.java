package com.sakaynect.live;

import com.sakaynect.auth.Account;
import org.springframework.web.socket.CloseStatus;
import org.springframework.web.socket.TextMessage;
import org.springframework.web.socket.WebSocketSession;

import java.io.IOException;
import java.util.HashMap;
import java.util.Map;
import java.util.concurrent.atomic.AtomicBoolean;

/** One WebSocket connection and what it has already been sent. */
final class LiveClient {

    record Area(double south, double west, double north, double east) {
        /** Limits how much of the map one client can subscribe to (about 45 km across). */
        static Area of(double s, double w, double n, double e) {
            if (!Geo.valid(s, w) || !Geo.valid(n, e) || s >= n || w >= e) return null;
            double lat = (s + n) / 2, lng = (w + e) / 2;
            double h = Math.min((n - s) / 2, 0.2), v = Math.min((e - w) / 2, 0.2);
            return new Area(lat - h, lng - v, lat + h, lng + v);
        }

        boolean contains(double lat, double lng) { return lat >= south && lat <= north && lng >= west && lng <= east; }
        double fromCenter(double lat, double lng) { return Geo.meters((south + north) / 2, (west + east) / 2, lat, lng); }
    }

    final Account account;
    private final WebSocketSession session;
    final AtomicBoolean sending = new AtomicBoolean();
    volatile Area area;
    volatile long lastHeard = System.currentTimeMillis();

    // touched only by the thread holding `sending`
    final Map<String, Long> sentVehicles = new HashMap<>();
    final Map<String, String> sentSections = new HashMap<>();
    long lastSent;

    // touched only by the connection's own message thread
    long lastLocation, windowStart;
    int windowCount;

    LiveClient(Account account, WebSocketSession session) {
        this.account = account;
        this.session = session;
    }

    void send(String frame) throws IOException { session.sendMessage(new TextMessage(frame)); }

    void close() {
        try { session.close(CloseStatus.GOING_AWAY); } catch (IOException ignored) { /* already gone */ }
    }
}
