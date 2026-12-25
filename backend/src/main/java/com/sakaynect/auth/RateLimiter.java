package com.sakaynect.auth;

import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

/** Fixed 15-minute windows, per key. */
@Component
public class RateLimiter {
    private static final long WINDOW_MS = 900_000;
    private record Window(long start, int count) {}
    private final Map<String, Window> windows = new ConcurrentHashMap<>();

    /** Counts one attempt and says whether it is still within the limit. */
    public boolean allow(String key, int max) {
        long now = System.currentTimeMillis();
        return windows.merge(key, new Window(now, 1),
                (old, one) -> now - old.start() > WINDOW_MS ? one : new Window(old.start(), old.count() + 1)).count() <= max;
    }

    public void reset(String key) { windows.remove(key); }

    @Scheduled(fixedDelay = WINDOW_MS)
    void cleanUp() {
        long now = System.currentTimeMillis();
        windows.values().removeIf(w -> now - w.start() > WINDOW_MS);
    }
}
