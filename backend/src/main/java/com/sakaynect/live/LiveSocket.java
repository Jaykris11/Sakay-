package com.sakaynect.live;

import com.fasterxml.jackson.core.JsonProcessingException;
import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.sakaynect.auth.Account;
import com.sakaynect.auth.SessionService;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Configuration;
import org.springframework.http.HttpStatus;
import org.springframework.http.server.ServerHttpRequest;
import org.springframework.http.server.ServerHttpResponse;
import org.springframework.web.socket.*;
import org.springframework.web.socket.config.annotation.*;
import org.springframework.web.socket.adapter.standard.StandardWebSocketSession;
import org.springframework.web.socket.handler.TextWebSocketHandler;
import org.springframework.web.socket.server.HandshakeInterceptor;

import java.io.IOException;
import java.util.List;
import java.util.Map;

/**
 * /ws/live. Client messages: {"t":"view",s,w,n,e}, {"t":"loc",lat,lng,acc,spd,hdg,route}, {"t":"online","on":true}, {"t":"seats","n":9}, {"t":"ping"}.
 * Apps sign in with the Authorization header. Browsers cannot set it, so the website offers the protocols "komyut" and its token.
 */
@Configuration
@EnableWebSocket
public class LiveSocket extends TextWebSocketHandler implements WebSocketConfigurer, HandshakeInterceptor, SubProtocolCapable {

    private static final String CLIENT = "client", ACCOUNT = "account", PROTOCOL = "komyut";
    private static final double MAX_ACCURACY_M = 100;

    private final LiveHub hub;
    private final SessionService sessions;
    private final ObjectMapper mapper;
    private final String[] origins;

    public LiveSocket(LiveHub hub, SessionService sessions, ObjectMapper mapper, @Value("${komyut.web-origins}") String[] origins) {
        this.hub = hub;
        this.sessions = sessions;
        this.mapper = mapper;
        this.origins = origins;
    }

    @Override
    public void registerWebSocketHandlers(WebSocketHandlerRegistry registry) {
        registry.addHandler(this, "/ws/live").addInterceptors(this).setAllowedOrigins(origins);   // browsers on other sites are refused
    }

    @Override
    public List<String> getSubProtocols() { return List.of(PROTOCOL); }

    @Override
    public boolean beforeHandshake(ServerHttpRequest req, ServerHttpResponse res, WebSocketHandler h, Map<String, Object> attrs) {
        String header = req.getHeaders().getFirst("Authorization"), offered = req.getHeaders().getFirst("Sec-WebSocket-Protocol");
        if (header == null && offered != null && offered.startsWith(PROTOCOL + ",")) header = "Bearer " + offered.substring(PROTOCOL.length() + 1).trim();
        Account a = sessions.resolve(header);
        if (a == null) {
            res.setStatusCode(HttpStatus.UNAUTHORIZED);
            return false;
        }
        attrs.put(ACCOUNT, a);
        return true;
    }

    @Override
    public void afterHandshake(ServerHttpRequest req, ServerHttpResponse res, WebSocketHandler h, Exception e) {}

    @Override
    public void afterConnectionEstablished(WebSocketSession session) {
        session.setTextMessageSizeLimit(2048);
        if (session instanceof StandardWebSocketSession s) {
            s.getNativeSession().getUserProperties().put("org.apache.tomcat.websocket.BLOCKING_SEND_TIMEOUT", 5000L);
        }
        LiveClient c = new LiveClient((Account) session.getAttributes().get(ACCOUNT), session);
        session.getAttributes().put(CLIENT, c);
        hub.connect(c);
        hub.push(c);
    }

    @Override
    protected void handleTextMessage(WebSocketSession session, TextMessage message) throws IOException {
        LiveClient c = (LiveClient) session.getAttributes().get(CLIENT);
        if (c == null) return;
        long now = System.currentTimeMillis();
        c.lastHeard = now;
        if (now - c.windowStart > 5000) { c.windowStart = now; c.windowCount = 0; }
        if (++c.windowCount > 40) {
            session.close(CloseStatus.POLICY_VIOLATION);
            return;
        }

        JsonNode m;
        try {
            m = mapper.readTree(message.getPayload());
        } catch (JsonProcessingException e) {
            session.close(CloseStatus.BAD_DATA);
            return;
        }
        switch (m.path("t").asText()) {
            case "view" -> {
                c.area = LiveClient.Area.of(num(m, "s"), num(m, "w"), num(m, "n"), num(m, "e"));
                hub.push(c);
            }
            case "loc" -> {
                double lat = num(m, "lat"), lng = num(m, "lng"), acc = m.path("acc").asDouble(0);
                if (now - c.lastLocation < 800 || !Geo.valid(lat, lng) || acc > MAX_ACCURACY_M) return;
                c.lastLocation = now;
                hub.location(c.account, lat, lng, optional(m, "spd", 60), optional(m, "hdg", 360), m.path("route").asText(null));
            }
            case "online" -> {
                // the cached account may predate verification, so re-read it
                Account fresh = sessions.reload(c.account.id());
                if (fresh != null) hub.setOnline(fresh, m.path("on").asBoolean());
                hub.push(c);
            }
            case "seats" -> {
                if (!m.path("n").isInt()) return;
                hub.countPassengers(c.account, m.path("n").asInt());
                hub.push(c);
            }
            default -> { /* ping, or a newer client's message */ }
        }
    }

    private static double num(JsonNode m, String key) { return m.path(key).isNumber() ? m.path(key).asDouble() : Double.NaN; }

    private static Double optional(JsonNode m, String key, double max) {
        double v = num(m, key);
        return v >= 0 && v <= max ? v : null;
    }

    @Override
    public void afterConnectionClosed(WebSocketSession session, CloseStatus status) {
        if (session.getAttributes().get(CLIENT) instanceof LiveClient c) hub.disconnect(c);
    }
}
