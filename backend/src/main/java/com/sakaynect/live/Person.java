package com.sakaynect.live;

import java.util.Set;
import java.util.UUID;
import java.util.concurrent.atomic.AtomicInteger;

/** A signed-in user's live state. A position is stored only while the user shares it with someone. */
final class Person {
    static final long FRESH_MS = 60_000;

    record Fix(double lat, double lng, double speed, String route, long at) {}

    final long id;
    final String name;
    final boolean driver;
    final AtomicInteger connections = new AtomicInteger();
    volatile boolean shareFriends, shareDrivers;
    volatile Fix fix;
    volatile String aboard;
    /** What drivers see instead of an account id. Changes every time sharing is switched on. */
    volatile String alias = UUID.randomUUID().toString().substring(0, 8);
    volatile Set<Long> friends = Set.of();

    Person(long id, String name, boolean driver) {
        this.id = id;
        this.name = name;
        this.driver = driver;
    }

    boolean fresh(long now) {
        Fix f = fix;
        return f != null && now - f.at() <= FRESH_MS;
    }

    static String activity(double speed) {
        return speed < 0.6 ? "STILL" : speed < 3 ? "WALKING" : "RIDING";
    }
}
