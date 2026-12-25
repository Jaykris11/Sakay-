package com.sakaynect;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.web.client.TestRestTemplate;
import org.springframework.boot.test.web.server.LocalServerPort;
import org.springframework.http.*;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.WebSocket;
import java.util.List;
import java.util.Map;
import java.util.concurrent.*;
import java.util.function.Predicate;

import static org.junit.jupiter.api.Assertions.*;

@SpringBootTest(webEnvironment = SpringBootTest.WebEnvironment.RANDOM_PORT)
class KomyutApiTest {

    @DynamicPropertySource
    static void db(DynamicPropertyRegistry r) {
        // override whatever application.properties says, so tests can never reach the real database
        r.add("spring.datasource.url", TestDatabase::url);
        r.add("spring.datasource.username", () -> "postgres");
        r.add("spring.datasource.password", () -> "postgres");
    }

    @LocalServerPort int port;
    @Autowired TestRestTemplate http;
    @Autowired JdbcTemplate jdbc;
    private final ObjectMapper mapper = new ObjectMapper();

    private ResponseEntity<JsonNode> call(HttpMethod method, String path, String token, Object body) {
        HttpHeaders h = new HttpHeaders();
        if (token != null) h.setBearerAuth(token);
        return http.exchange(path, method, new HttpEntity<>(body, h), JsonNode.class);
    }

    private String register(String email, String role, String plate) {
        var res = call(HttpMethod.POST, "/api/auth/register", null, Map.of("fullName", email.split("@")[0], "email", email,
                "password", "longenough", "role", role, "vehiclePlate", plate, "terminal", "Lipa–Robinsons Assoc."));
        assertEquals(HttpStatus.CREATED, res.getStatusCode(), String.valueOf(res.getBody()));
        return res.getBody().get("token").asText();
    }

    private void share(String token, boolean friends, boolean drivers) {
        assertEquals(200, call(HttpMethod.PUT, "/api/me/sharing", token, Map.of("friends", friends, "drivers", drivers)).getStatusCode().value());
    }

    /** Collects the latest value of every section, the way the app does. */
    private class Live implements WebSocket.Listener {
        final BlockingQueue<JsonNode> frames = new LinkedBlockingQueue<>();
        final Map<String, JsonNode> latest = new ConcurrentHashMap<>();
        final StringBuilder buffer = new StringBuilder();
        final WebSocket ws;

        Live(String token) {
            ws = HttpClient.newHttpClient().newWebSocketBuilder().header("Authorization", "Bearer " + token)
                    .buildAsync(URI.create("ws://localhost:" + port + "/ws/live"), this).join();
        }

        @Override public CompletionStage<?> onText(WebSocket w, CharSequence data, boolean last) {
            buffer.append(data);
            if (last) {
                try { frames.add(mapper.readTree(buffer.toString())); } catch (Exception e) { throw new IllegalStateException(e); }
                buffer.setLength(0);
            }
            w.request(1);
            return null;
        }

        void send(String json) { ws.sendText(json, true).join(); }

        JsonNode await(String section, Predicate<JsonNode> ok) throws InterruptedException {
            long end = System.currentTimeMillis() + 8000;
            while (true) {
                JsonNode now = latest.get(section);
                if (now != null && ok.test(now)) return now;
                JsonNode f = frames.poll(Math.max(1, end - System.currentTimeMillis()), TimeUnit.MILLISECONDS);
                assertNotNull(f, "timed out waiting for " + section + ", last was " + now);
                f.fields().forEachRemaining(e -> latest.put(e.getKey(), e.getValue()));
            }
        }
    }

    private static final String VIEW = "{\"t\":\"view\",\"s\":13.93,\"w\":121.14,\"n\":13.96,\"e\":121.17}";

    @org.springframework.beans.factory.annotation.Autowired com.sakaynect.auth.RateLimiter limiter;

    @Test
    void everythingPrivateNeedsASession() {
        for (String path : new String[] { "/api/me", "/api/friends", "/api/traffic", "/api/vehicles/JEP-301/eta?lat=1&lng=1" }) {
            assertEquals(401, call(HttpMethod.GET, path, null, null).getStatusCode().value(), path);
            assertEquals(401, call(HttpMethod.GET, path, "made-up", null).getStatusCode().value(), path);
        }
        assertThrows(CompletionException.class, () -> new Live("made-up"));
        assertEquals(200, call(HttpMethod.GET, "/api/terminals", null, null).getStatusCode().value());
        assertEquals(404, call(HttpMethod.GET, "/api/transit/state", register("old@t.ph", "COMMUTER", ""), null).getStatusCode().value());
    }

    @Test
    void onlyOurWebsiteCanUseTheApiFromABrowser() {
        assertEquals("OK", http.getForObject("/health", String.class));
        HttpHeaders ours = new HttpHeaders(), other = new HttpHeaders();
        ours.setOrigin("https://komyutlipa.vercel.app");
        other.setOrigin("https://example.com");
        var routes = http.exchange("/api/routes", HttpMethod.GET, new HttpEntity<>(ours), JsonNode.class);
        assertEquals("https://komyutlipa.vercel.app", routes.getHeaders().getAccessControlAllowOrigin());
        assertEquals(6, routes.getBody().size());
        assertEquals(403, http.exchange("/api/routes", HttpMethod.GET, new HttpEntity<>(other), String.class).getStatusCode().value());
        var signedOut = http.exchange("/api/me", HttpMethod.GET, new HttpEntity<>(ours), String.class);
        assertEquals(401, signedOut.getStatusCode().value());
        assertEquals("https://komyutlipa.vercel.app", signedOut.getHeaders().getAccessControlAllowOrigin(), "or the page cannot tell it is signed out");
        ours.setAccessControlRequestMethod(HttpMethod.PUT);
        ours.setAccessControlRequestHeaders(List.of("authorization", "content-type"));
        assertEquals(200, http.exchange("/api/me/sharing", HttpMethod.OPTIONS, new HttpEntity<>(ours), String.class).getStatusCode().value());
    }

    @Test
    void aBrowserSignsInToLiveWithItsTokenAsAProtocol() {
        String token = register("browser@t.ph", "COMMUTER", "");
        assertEquals(200, call(HttpMethod.POST, "/api/auth/login", null, Map.of("email", "browser@t.ph", "password", "longenough")).getStatusCode().value());
        var builder = HttpClient.newHttpClient().newWebSocketBuilder();
        URI live = URI.create("ws://localhost:" + port + "/ws/live");
        WebSocket ws = builder.subprotocols("komyut", token).buildAsync(live, new WebSocket.Listener() {}).join();
        assertEquals("komyut", ws.getSubprotocol(), "the token must not be echoed back");
        ws.abort();
        assertThrows(Exception.class, () -> builder.subprotocols("komyut", "wrong").buildAsync(live, new WebSocket.Listener() {}).join());
    }

    @Test
    void theDriverCountsPassengersAndEveryoneSeesIt() throws Exception {
        String driver = register("seats.d@t.ph", "DRIVER", "TST 909"), commuter = register("seats.c@t.ph", "COMMUTER", "");
        jdbc.update("UPDATE users SET driver_verified = TRUE WHERE email = 'seats.d@t.ph'");
        Live d = new Live(driver), c = new Live(commuter);
        c.send(VIEW);
        d.send("{\"t\":\"online\",\"on\":true}");
        assertTrue(d.await("me", x -> x.get("online").asBoolean()).get("passengers").isNull());
        d.send("{\"t\":\"loc\",\"lat\":13.9502,\"lng\":121.1582,\"spd\":7}");
        d.send("{\"t\":\"seats\",\"n\":9}");
        assertEquals(18, d.await("me", x -> x.path("passengers").asInt(-1) == 9).get("capacity").asInt());
        c.await("vehicles", x -> x.toString().contains("\"passengers\":9"));
        for (String bad : new String[] { "19", "-1", "\"5\"", "2.5" }) d.send("{\"t\":\"seats\",\"n\":" + bad + "}");
        c.send("{\"t\":\"seats\",\"n\":1}");
        d.send("{\"t\":\"seats\",\"n\":18}");
        c.await("vehicles", x -> x.toString().contains("\"passengers\":18"));
        assertTrue(c.frames.stream().noneMatch(f -> f.toString().contains("\"passengers\":1,") || f.toString().contains("\"passengers\":2,") || f.toString().contains("\"passengers\":5,")));
    }

    @Test
    void demoAccountsSignInAndRoleMismatchIsExplained() {
        var ok = call(HttpMethod.POST, "/api/auth/login", null, Map.of("email", "JUAN@komyut.test", "password", "password123", "role", "COMMUTER"));
        assertEquals(200, ok.getStatusCode().value(), String.valueOf(ok.getBody()));
        assertFalse(ok.getBody().toString().contains("$2a$"));
        String token = ok.getBody().get("token").asText();
        var wrongRole = call(HttpMethod.POST, "/api/auth/login", null, Map.of("email", "juan@komyut.test", "password", "password123", "role", "DRIVER"));
        assertEquals(403, wrongRole.getStatusCode().value());
        assertTrue(wrongRole.getBody().get("message").asText().contains("commuter account"));
        assertEquals(204, call(HttpMethod.POST, "/api/auth/logout", token, null).getStatusCode().value());
        assertEquals(401, call(HttpMethod.GET, "/api/me", token, null).getStatusCode().value());
    }

    @Test
    void repeatedWrongPasswordsAreBlocked() {
        int last = 0;
        for (int i = 0; i < 11; i++) last = call(HttpMethod.POST, "/api/auth/login", null, Map.of("email", "bea@komyut.test", "password", "nope" + i, "role", "COMMUTER")).getStatusCode().value();
        assertEquals(429, last);
    }

    @Test
    void oneAddressCannotTryEndlessAccounts() {
        String key = "login|127.0.0.1";
        try {
            for (int i = 0; i < 300; i++) limiter.allow(key, 300);
            assertEquals(429, call(HttpMethod.POST, "/api/auth/login", null, Map.of("email", "new@t.ph", "password", "x", "role", "COMMUTER")).getStatusCode().value());
        } finally { limiter.reset(key); }
    }

    @Test
    void passwordsLongerThanBcryptReadsAreRefused() {
        var res = call(HttpMethod.POST, "/api/auth/register", null, Map.of("fullName", "Test", "email", "long@t.ph", "password", "ñ".repeat(40), "role", "COMMUTER"));
        assertEquals(400, res.getStatusCode().value());
    }

    @Test
    void migrationCanRunAgainWithoutChangingData() {
        register("pending@t.ph", "DRIVER", "PEND 1");
        long users = jdbc.queryForObject("SELECT COUNT(*) FROM users", Long.class);
        TestDatabase.run("migrations/001_komyut.sql");
        assertTrue(users <= jdbc.queryForObject("SELECT COUNT(*) FROM users", Long.class));
        assertFalse(jdbc.queryForObject("SELECT driver_verified FROM users WHERE email = 'pending@t.ph'", Boolean.class), "re-running must not approve new drivers");
    }

    @Test
    void onlyAdministratorsApproveDriversAndDecliningTakesThemOffTheMap() throws Exception {
        String boss = register("boss@t.ph", "COMMUTER", ""), driver = register("new.driver@t.ph", "DRIVER", "NEW 1");
        long id = jdbc.queryForObject("SELECT id FROM users WHERE email = 'new.driver@t.ph'", Long.class);
        String path = "/api/admin/drivers/" + id;
        assertEquals(401, call(HttpMethod.GET, "/api/admin/drivers", null, null).getStatusCode().value());
        assertEquals(403, call(HttpMethod.GET, "/api/admin/drivers", boss, null).getStatusCode().value());
        assertEquals(403, call(HttpMethod.PUT, path, driver, Map.of("approved", true)).getStatusCode().value(), "drivers cannot approve themselves");

        jdbc.update("UPDATE users SET is_admin = TRUE WHERE email = 'boss@t.ph'");
        assertTrue(call(HttpMethod.GET, "/api/me", boss, null).getBody().get("admin").asBoolean());
        assertTrue(call(HttpMethod.GET, "/api/admin/drivers", boss, null).getBody().findValuesAsText("status").contains("WAITING"));
        assertEquals("APPROVED", call(HttpMethod.PUT, path, boss, Map.of("approved", true)).getBody().get("status").asText());
        Live d = new Live(driver);
        d.send("{\"t\":\"online\",\"on\":true}");
        d.await("me", x -> x.get("online").asBoolean());

        assertEquals("DECLINED", call(HttpMethod.PUT, path, boss, Map.of("approved", false)).getBody().get("status").asText());
        Live again = new Live(driver);
        again.send("{\"t\":\"online\",\"on\":true}");
        assertFalse(again.await("me", x -> true).get("online").asBoolean());
        long commuter = jdbc.queryForObject("SELECT id FROM users WHERE email = 'boss@t.ph'", Long.class);
        assertEquals(404, call(HttpMethod.PUT, "/api/admin/drivers/" + commuter, boss, Map.of("approved", true)).getStatusCode().value());
        assertTrue(jdbc.queryForObject("SELECT is_admin FROM users WHERE email = 'boss@t.ph'", Boolean.class), "saving a profile must not clear the flag");
    }

    @Test
    void demoAccountsWorkAndTheScriptCanRunAgain() {
        TestDatabase.run("demo_accounts.sql", "migrations/002_driver_approval.sql", "migrations/003_ibaan_route.sql");
        assertEquals(26, jdbc.queryForObject("SELECT COUNT(*) FROM users WHERE email LIKE '%@demo.komyut'", Integer.class));
        assertEquals(6, jdbc.queryForObject("SELECT COUNT(DISTINCT route_name) FROM vehicles WHERE plate LIKE 'DEMO %'", Integer.class));
        assertEquals(1, jdbc.queryForObject("SELECT COUNT(*) FROM route_stops WHERE name = 'Ibaan Public Market'", Integer.class));
        assertEquals(java.util.Set.of("JEEPNEY", "TRICYCLE"), java.util.Set.copyOf(jdbc.queryForList(
                "SELECT vehicle_type FROM todas WHERE route_name = 'Redemptorist Lipa → Ibaan Public Market'", String.class)));
        for (String[] a : new String[][] {{"driver5@demo.komyut", "DRIVER"}, {"commuter2@demo.komyut", "COMMUTER"}}) {
            var res = call(HttpMethod.POST, "/api/auth/login", null, Map.of("email", a[0], "password", "KomyutDemo5", "role", a[1]));
            assertEquals(200, res.getStatusCode().value());
            assertFalse(res.getBody().get("user").get("admin").asBoolean());
        }
    }

    @Test
    void onlyVerifiedLiveDriversSeeOptedInCommutersAndNeverWhoTheyAre() throws Exception {
        String commuter = register("secret.name@t.ph", "COMMUTER", ""), driver = register("driver1@t.ph", "DRIVER", "TST 101");
        Live c = new Live(commuter), d = new Live(driver);
        d.send("{\"t\":\"online\",\"on\":true}");
        assertFalse(d.await("me", x -> true).get("online").asBoolean(), "unverified driver must stay offline");

        jdbc.update("UPDATE users SET driver_verified = TRUE WHERE email = 'driver1@t.ph'");
        c.send("{\"t\":\"loc\",\"lat\":13.94312,\"lng\":121.15041}");     // not sharing yet: must be dropped
        d.send("{\"t\":\"online\",\"on\":true}");
        d.await("me", x -> x.get("online").asBoolean());
        assertEquals(0, d.await("commuters", x -> true).size());
        Thread.sleep(900);
        d.send("{\"t\":\"loc\",\"lat\":13.9435,\"lng\":121.1503,\"spd\":5}");
        Thread.sleep(2500);
        assertEquals(0, d.await("commuters", x -> true).size());

        share(commuter, false, true);
        c.send("{\"t\":\"loc\",\"lat\":13.94312,\"lng\":121.15041,\"spd\":0}");
        JsonNode seen = d.await("commuters", x -> x.size() == 1).get(0);
        assertEquals(13.943, seen.get("lat").asDouble(), 1e-9, "position must be approximate");
        assertEquals("STILL", seen.get("activity").asText());
        assertFalse(seen.toString().contains("secret"));
        assertNull(c.latest.get("commuters"));

        share(commuter, false, false);
        d.await("commuters", x -> x.isEmpty());
        c.await("me", x -> !x.get("shareDrivers").asBoolean());
        assertNull(c.latest.get("commuters"), "commuters never receive other commuters");
    }

    @Test
    void vehiclesAppearOnlyInsideTheViewWithEtaAndRiding() throws Exception {
        String driver = register("driver2@t.ph", "DRIVER", "TST 202"), commuter = register("rider@t.ph", "COMMUTER", "");
        jdbc.update("UPDATE users SET driver_verified = TRUE WHERE email = 'driver2@t.ph'");
        Live d = new Live(driver), c = new Live(commuter), far = new Live(commuter);
        c.send(VIEW);
        far.send("{\"t\":\"view\",\"s\":14.5,\"w\":120.9,\"n\":14.6,\"e\":121.0}");
        d.send("{\"t\":\"online\",\"on\":true}");
        d.await("me", x -> x.get("online").asBoolean());
        d.send("{\"t\":\"loc\",\"lat\":13.9502,\"lng\":121.1582,\"spd\":7,\"hdg\":225}");
        Predicate<JsonNode> mine = x -> x.toString().contains("TST 202");
        JsonNode v = c.await("vehicles", mine);
        assertFalse(v.toString().contains("driver2"), "driver identity must not be public");
        assertTrue(v.toString().contains("\"status\":\"LIVE\""));

        var eta = call(HttpMethod.GET, "/api/vehicles/TST 202/eta?lat=13.9435&lng=121.1503", commuter, null).getBody();
        assertTrue(eta.get("available").asBoolean(), eta.toString());
        assertTrue(eta.get("minMinutes").asInt() >= 1 && eta.get("maxMinutes").asInt() < 30, eta.toString());

        assertEquals(409, call(HttpMethod.POST, "/api/ride", commuter, Map.of("plate", "TST 202", "lat", 13.90, "lng", 121.1)).getStatusCode().value());
        assertEquals(409, call(HttpMethod.POST, "/api/ride", commuter, Map.of("plate", "TST 202", "lat", "NaN", "lng", "NaN")).getStatusCode().value());
        assertEquals(200, call(HttpMethod.POST, "/api/ride", commuter, Map.of("plate", "TST 202", "lat", 13.9502, "lng", 121.1582)).getStatusCode().value());
        c.await("me", x -> "TST 202".equals(x.get("aboard").asText()));

        d.send("{\"t\":\"online\",\"on\":false}");
        c.await("gone", mine);
        c.await("me", x -> x.get("aboard").isNull());
        assertTrue(far.latest.get("vehicles") == null && far.frames.stream().noneMatch(f -> f.has("vehicles")));
    }

    @Test
    void friendsMustBothAgreeAndShareBeforeALocationIsVisible() throws Exception {
        String ana = register("ana.f@t.ph", "COMMUTER", ""), ben = register("ben.f@t.ph", "COMMUTER", "");
        Live a = new Live(ana), b = new Live(ben);
        share(ben, true, false);
        call(HttpMethod.POST, "/api/friends", ana, Map.of("email", "ben.f@t.ph"));
        b.send("{\"t\":\"loc\",\"lat\":13.945,\"lng\":121.155}");
        Thread.sleep(2500);
        assertEquals(0, a.await("friends", x -> true).size(), "a one-sided request must reveal nothing");

        JsonNode list = call(HttpMethod.GET, "/api/friends", ben, null).getBody();
        assertEquals(1, list.get("incoming").size());
        list = call(HttpMethod.POST, "/api/friends", ben, Map.of("email", "ana.f@t.ph")).getBody();
        assertEquals(1, list.get("friends").size());
        JsonNode seen = a.await("friends", x -> x.size() == 1).get(0);
        assertEquals(13.945, seen.get("lat").asDouble(), 1e-9);
        assertEquals(0, b.await("friends", x -> true).size(), "ana does not share");

        call(HttpMethod.DELETE, "/api/friends/" + list.get("friends").get(0).get("id").asLong(), ben, null);
        a.await("friends", x -> x.isEmpty());
    }
}
