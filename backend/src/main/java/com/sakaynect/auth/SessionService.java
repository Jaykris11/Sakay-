package com.sakaynect.auth;

import com.sakaynect.repository.UserRepository;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.util.Base64;
import java.util.HexFormat;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

/** Opaque bearer tokens. Only their SHA-256 is stored, so a leaked table cannot be used to sign in. */
@Service
public class SessionService {

    private static final long CACHE_MS = 300_000;
    private record Cached(Account account, long until) {}

    private final Map<String, Cached> cache = new ConcurrentHashMap<>();
    private final SecureRandom random = new SecureRandom();
    private final JdbcTemplate jdbc;
    private final UserRepository users;

    public SessionService(JdbcTemplate jdbc, UserRepository users) {
        this.jdbc = jdbc;
        this.users = users;
    }

    public String create(long userId) {
        byte[] raw = new byte[32];
        random.nextBytes(raw);
        String token = Base64.getUrlEncoder().withoutPadding().encodeToString(raw);
        jdbc.update("INSERT INTO user_sessions (token_hash, user_id, expires_at) VALUES (?, ?, NOW() + INTERVAL '30 days')",
                hash(token), userId);
        return token;
    }

    /** Accepts an Authorization header value. Returns null when it is not a valid session. */
    public Account resolve(String header) {
        if (header == null || !header.startsWith("Bearer ") || header.length() > 200) return null;
        String hash = hash(header.substring(7));
        long now = System.currentTimeMillis();
        Cached c = cache.get(hash);
        if (c != null && c.until() > now) return c.account();
        List<Long> ids = jdbc.queryForList("SELECT user_id FROM user_sessions WHERE token_hash = ? AND expires_at > NOW()", Long.class, hash);
        Account a = ids.isEmpty() ? null : reload(ids.get(0));
        if (a == null) cache.remove(hash);
        else cache.put(hash, new Cached(a, now + CACHE_MS));
        return a;
    }

    public Account reload(long userId) {
        return users.findById(userId).map(Account::of).orElse(null);
    }

    /** Makes the next request see changed account details. */
    public void forget(long userId) { cache.values().removeIf(c -> c.account().id() == userId); }

    public void revoke(String header) {
        String hash = hash(header.substring(7));
        jdbc.update("DELETE FROM user_sessions WHERE token_hash = ?", hash);
        cache.remove(hash);
    }

    @Scheduled(fixedDelay = 3_600_000, initialDelay = 60_000)
    void cleanUp() {
        long now = System.currentTimeMillis();
        cache.values().removeIf(c -> c.until() < now);
        jdbc.update("DELETE FROM user_sessions WHERE expires_at < NOW()");
    }

    private static String hash(String token) {
        try {
            return HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(token.getBytes(StandardCharsets.UTF_8)));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }
}
