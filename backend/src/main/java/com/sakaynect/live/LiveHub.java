package com.sakaynect.live;

import com.fasterxml.jackson.core.JsonProcessingException;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.sakaynect.auth.Account;
import com.sakaynect.model.Vehicle;
import com.sakaynect.repository.FriendshipRepository;
import com.sakaynect.repository.VehicleRepository;
import com.sakaynect.service.TrafficService;
import jakarta.annotation.PreDestroy;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

import java.util.*;
import java.util.concurrent.*;

/**
 * All live positions, in memory only: location updates never touch the database.
 * Every tick each connection is sent just what changed inside the area it is looking at.
 * shortcut: one backend instance and linear scans per tick; past ~10k users share state through Redis and add a grid index.
 */
@Component
public class LiveHub {

    private static final Logger log = LoggerFactory.getLogger(LiveHub.class);
    static final double COMMUTER_RADIUS_M = 1000;
    private static final int MAX_VEHICLES_IN_VIEW = 150;
    private static final long KEEPALIVE_MS = 20_000;
    private static final long SILENT_CLIENT_MS = 90_000;

    public record NearbyCommuter(String id, double lat, double lng, int meters, String activity, String route, long at) {}
    public record FriendView(long id, String name, double lat, double lng, String activity, String plate, String vehicleType, long at) {}
    public record Self(boolean online, String aboard, boolean shareFriends, boolean shareDrivers, Integer passengers, Integer capacity) {}
    public record Eta(boolean available, String reason, Integer minMinutes, Integer maxMinutes, Integer meters, String basis) {}
    private record Encoded(long version, String json) {}

    private final Map<Long, Person> people = new ConcurrentHashMap<>();
    private final Map<Long, LiveVehicle> vehicles = new ConcurrentHashMap<>();
    private final Map<String, Encoded> encoded = new ConcurrentHashMap<>();
    private final Set<LiveClient> clients = ConcurrentHashMap.newKeySet();
    private final ExecutorService senders = Executors.newFixedThreadPool(24, r -> {
        Thread t = new Thread(r, "live-send");
        t.setDaemon(true);
        return t;
    });

    private final RouteCatalog routes;
    private final TrafficService traffic;
    private final VehicleRepository vehicleRepository;
    private final FriendshipRepository friendships;
    private final ObjectMapper mapper;

    public LiveHub(RouteCatalog routes, TrafficService traffic, VehicleRepository vehicleRepository,
                   FriendshipRepository friendships, ObjectMapper mapper) {
        this.routes = routes;
        this.traffic = traffic;
        this.vehicleRepository = vehicleRepository;
        this.friendships = friendships;
        this.mapper = mapper;
    }

    // ---------- connections ----------

    void connect(LiveClient client) {
        Account a = client.account;
        Set<Long> friends = Set.copyOf(friendships.findMutualFriendIds(a.email()));
        people.compute(a.id(), (id, existing) -> {
            Person p = existing != null ? existing : new Person(id, a.fullName(), a.isDriver());
            p.friends = friends;
            p.connections.incrementAndGet();
            if (existing == null) {
                p.shareFriends = a.shareWithFriends();
                p.shareDrivers = a.shareWithDrivers();
            }
            return p;
        });
        clients.add(client);
    }

    void disconnect(LiveClient client) {
        if (!clients.remove(client)) return;
        Person p = people.get(client.account.id());
        if (p != null) p.connections.decrementAndGet();
    }

    // ---------- updates from clients ----------

    void location(Account a, double lat, double lng, Double speed, Double heading, String route) {
        Person p = people.get(a.id());
        if (p == null) return;
        long now = System.currentTimeMillis();
        LiveVehicle v = vehicles.get(a.id());
        if (v != null) {
            if (v.move(lat, lng, speed, heading, now) && v.moving()) traffic.observe(v.plate, v.lat(), v.lng(), v.speed());
            return;
        }
        if (p.driver || !(p.shareFriends || p.shareDrivers)) return;
        p.fix = new Person.Fix(lat, lng, speed == null ? 0 : speed, routes.get(route) == null ? null : route, now);
        if (!(p.shareFriends || p.shareDrivers)) p.fix = null;   // sharing was switched off while we stored it
    }

    /** Puts a verified driver's own vehicle on (or takes it off) the map. Returns false if not allowed. */
    public boolean setOnline(Account a, boolean online) {
        if (!online) {
            vehicles.remove(a.id());
            return true;
        }
        if (!a.isDriver() || !a.driverVerified()) return false;
        if (vehicles.containsKey(a.id())) return true;
        Vehicle v = vehicleRepository.findFirstByDriverEmailIgnoreCase(a.email()).orElse(null);
        if (v == null) return false;
        vehicles.putIfAbsent(a.id(), new LiveVehicle(a.id(), v.getPlate(), v.getVehicleType(), v.getRouteName(),
                v.getLabel(), v.getCapacity(), routes.get(v.getRouteName())));
        traffic.recordRide(a.email(), v.getRouteName());
        return true;
    }

    /** Only ever changes the caller's own live vehicle. */
    void countPassengers(Account a, int n) {
        LiveVehicle v = vehicles.get(a.id());
        if (v != null) v.count(n, System.currentTimeMillis());
    }

    public void setSharing(long userId, boolean friends, boolean drivers) {
        Person p = people.get(userId);
        if (p == null) return;
        if (drivers && !p.shareDrivers) p.alias = UUID.randomUUID().toString().substring(0, 8);
        p.shareFriends = friends;
        p.shareDrivers = drivers;
        if (!friends && !drivers) p.fix = null;
    }

    public void refreshFriends(long userId, String email) {
        Person p = people.get(userId);
        if (p != null) p.friends = Set.copyOf(friendships.findMutualFriendIds(email));
    }

    /** Drops everything live about a user who signed out. */
    public void signOut(long userId) {
        vehicles.remove(userId);
        Person p = people.get(userId);
        if (p != null) { p.fix = null; p.aboard = null; }
        for (LiveClient c : clients) if (c.account.id() == userId) c.close();
    }

    // ---------- riding ----------

    public LiveVehicle findVehicle(String plate) {
        for (LiveVehicle v : vehicles.values()) if (v.plate.equalsIgnoreCase(plate)) return v;
        return null;
    }

    /** Returns an error message, or null when the commuter is now marked as riding. */
    public String board(Account a, String plate, double lat, double lng) {
        Person p = people.get(a.id());
        LiveVehicle v = findVehicle(plate);
        if (p == null || p.driver) return "Open the map first, then try again.";
        if (v == null || !v.fresh()) return "That vehicle is no longer live.";
        if (!Geo.valid(lat, lng) || Geo.meters(lat, lng, v.lat(), v.lng()) > 200) return "You need to be at the vehicle to mark that you are riding it.";
        if (!v.plate.equals(p.aboard)) traffic.recordRide(a.email(), v.route);
        p.aboard = v.plate;
        return null;
    }

    public void leave(long userId) {
        Person p = people.get(userId);
        if (p != null) p.aboard = null;
    }

    public Eta eta(String plate, double lat, double lng) {
        LiveVehicle v = findVehicle(plate);
        if (v == null || !v.located()) return unavailable("This vehicle is not live right now.");
        double[] approach = v.approach(lat, lng);
        if (approach == null) {
            return unavailable(v.moving() ? "This vehicle is not heading along a route near you."
                    : "No estimate while the vehicle is parked or its signal is delayed.");
        }
        Double corridor = traffic.liveSpeed(v.route);
        double mps = Math.max(2, Math.min(12, corridor != null ? (corridor + approach[1]) / 2 : approach[1]));
        int min = (int) Math.max(1, Math.floor(approach[0] / (mps * 1.25) / 60));
        int max = (int) Math.max(min + 1, Math.ceil(approach[0] / (mps * 0.75) / 60));
        return new Eta(true, null, min, max, (int) Math.round(approach[0]), corridor != null ? "LIVE_TRAFFIC" : "VEHICLE_SPEED");
    }

    private static Eta unavailable(String reason) { return new Eta(false, reason, null, null, null, null); }

    // ---------- broadcasting ----------

    @Scheduled(fixedDelay = 2000)
    public void tick() {
        long now = System.currentTimeMillis();
        for (LiveVehicle v : vehicles.values()) if (v.expire(now)) vehicles.remove(v.driverId, v);
        for (Person p : people.values()) {
            Person.Fix f = p.fix;
            if (f != null && now - f.at() > Person.FRESH_MS) { p.fix = null; f = null; }
            if (p.aboard != null) {
                LiveVehicle v = findVehicle(p.aboard);
                if (v == null || (f != null && v.fresh() && Geo.meters(f.lat(), f.lng(), v.lat(), v.lng()) > 400)) p.aboard = null;
            }
            if (p.connections.get() == 0 && p.fix == null) {
                people.computeIfPresent(p.id, (id, x) -> x.connections.get() == 0 && x.fix == null ? null : x);
            }
        }
        encoded.keySet().removeIf(plate -> findVehicle(plate) == null);
        for (LiveClient c : clients) {
            if (now - c.lastHeard > SILENT_CLIENT_MS) c.close();
            else push(c);
        }
    }

    /** Renders and sends one frame. If the last one is still going out, this is skipped and the next one catches up. */
    void push(LiveClient c) {
        if (!c.sending.compareAndSet(false, true)) return;
        try {
            senders.execute(() -> {
                try {
                    String frame = render(c, System.currentTimeMillis());
                    if (frame != null) c.send(frame);
                } catch (Exception e) {
                    log.debug("Closing a live connection: {}", e.toString());
                    c.close();
                } finally {
                    c.sending.set(false);
                }
            });
        } catch (RejectedExecutionException e) {
            c.sending.set(false);
        }
    }

    private String render(LiveClient c, long now) throws JsonProcessingException {
        StringBuilder out = new StringBuilder("{\"now\":").append(now);
        int empty = out.length();

        LiveClient.Area area = c.area;
        if (area != null) {
            List<LiveVehicle> inView = new ArrayList<>();
            for (LiveVehicle v : vehicles.values()) if (v.located() && area.contains(v.lat(), v.lng())) inView.add(v);
            if (inView.size() > MAX_VEHICLES_IN_VIEW) {
                // positions move while we sort, so take each distance once
                Map<LiveVehicle, Double> d = new IdentityHashMap<>();
                for (LiveVehicle v : inView) d.put(v, area.fromCenter(v.lat(), v.lng()));
                inView.sort(Comparator.comparingDouble(d::get));
                inView = inView.subList(0, MAX_VEHICLES_IN_VIEW);
            }
            StringJoiner changed = new StringJoiner(",");
            Set<String> present = new HashSet<>();
            for (LiveVehicle v : inView) {
                present.add(v.plate);
                Encoded e = encode(v);
                if (!Objects.equals(c.sentVehicles.put(v.plate, e.version()), e.version())) changed.add(e.json());
            }
            List<String> gone = new ArrayList<>();
            c.sentVehicles.keySet().removeIf(plate -> !present.contains(plate) && gone.add(plate));
            if (changed.length() > 0) out.append(",\"vehicles\":[").append(changed).append(']');
            if (!gone.isEmpty()) out.append(",\"gone\":").append(mapper.writeValueAsString(gone));
        }

        Person me = people.get(c.account.id());
        if (me != null) {
            LiveVehicle own = vehicles.get(me.id);
            appendIfChanged(out, c, "me", new Self(own != null, me.aboard, me.shareFriends, me.shareDrivers,
                    own == null ? null : own.passengers(), own == null ? null : own.capacity));
            appendIfChanged(out, c, "friends", friendsOf(me, now));
            if (me.driver) appendIfChanged(out, c, "commuters", commutersNear(me, now));
        }

        if (out.length() == empty && now - c.lastSent < KEEPALIVE_MS) return null;
        c.lastSent = now;
        return out.append('}').toString();
    }

    private void appendIfChanged(StringBuilder out, LiveClient c, String key, Object value) throws JsonProcessingException {
        String json = mapper.writeValueAsString(value);
        if (json.equals(c.sentSections.put(key, json))) return;
        out.append(",\"").append(key).append("\":").append(json);
    }

    private Encoded encode(LiveVehicle v) throws JsonProcessingException {
        Encoded e = encoded.get(v.plate);
        long version = v.version();
        if (e != null && e.version() == version) return e;
        e = new Encoded(version, mapper.writeValueAsString(v.view()));
        encoded.put(v.plate, e);
        return e;
    }

    List<FriendView> friendsOf(Person me, long now) {
        List<FriendView> out = new ArrayList<>();
        for (Long id : me.friends) {
            Person f = people.get(id);
            if (f == null || !f.shareFriends || !f.friends.contains(me.id)) continue;
            LiveVehicle own = vehicles.get(id);
            if (own != null) {
                if (!own.located()) continue;
                LiveVehicle.View v = own.view();
                out.add(new FriendView(id, f.name, v.lat(), v.lng(), "DRIVING", v.plate(), v.type(), v.at()));
                continue;
            }
            Person.Fix fix = f.fix;
            if (fix == null || !f.fresh(now)) continue;
            LiveVehicle ride = f.aboard == null ? null : findVehicle(f.aboard);
            out.add(new FriendView(id, f.name, fix.lat(), fix.lng(), ride != null ? "RIDING" : Person.activity(fix.speed()),
                    ride == null ? null : ride.plate, ride == null ? null : ride.type, fix.at()));
        }
        out.sort(Comparator.comparing(FriendView::name));
        return out;
    }

    /**
     * Commuters a driver may see: only opted-in ones, only while the driver is live on the road, only within 1 km,
     * with no identity and a position rounded to about 100 m. Distances use the rounded point, so they reveal nothing more.
     */
    List<NearbyCommuter> commutersNear(Person me, long now) {
        LiveVehicle v = vehicles.get(me.id);
        if (v == null || !v.fresh()) return List.of();
        List<NearbyCommuter> out = new ArrayList<>();
        for (Person p : people.values()) {
            Person.Fix f = p.fix;
            if (p.driver || !p.shareDrivers || f == null || p.aboard != null || !p.fresh(now)) continue;
            double lat = Math.round(f.lat() * 1000) / 1000.0, lng = Math.round(f.lng() * 1000) / 1000.0;
            double d = Geo.meters(v.lat(), v.lng(), lat, lng);
            if (d > COMMUTER_RADIUS_M) continue;
            out.add(new NearbyCommuter(p.alias, lat, lng, (int) (Math.round(d / 50) * 50), Person.activity(f.speed()),
                    f.route(), f.at() / 10_000 * 10_000));
        }
        out.sort(Comparator.comparingInt(NearbyCommuter::meters).thenComparing(NearbyCommuter::id));
        return out.size() > 100 ? out.subList(0, 100) : out;
    }

    public Map<String, Integer> stats() {
        return Map.of("connections", clients.size(), "vehicles", vehicles.size());
    }

    @PreDestroy
    void stop() { senders.shutdownNow(); }
}
