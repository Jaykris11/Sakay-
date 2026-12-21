package com.sakaynect.controller;

import com.sakaynect.model.Friendship;
import com.sakaynect.model.Rental;
import com.sakaynect.model.Vehicle;
import com.sakaynect.model.VehicleReview;
import com.sakaynect.repository.FriendshipRepository;
import com.sakaynect.repository.RentalRepository;
import com.sakaynect.repository.VehicleRepository;
import com.sakaynect.repository.VehicleReviewRepository;
import com.sakaynect.service.NotifyHub;
import com.sakaynect.service.PathUtil;
import com.sakaynect.service.SimulationService;
import com.sakaynect.service.TrafficService;
import com.sakaynect.service.TripTracker;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

/**
 * Optional "Real-time notification & event alert" endpoints. Completely separate from /api/transit:
 * if the app never calls these, nothing else changes.
 */
@RestController
@RequestMapping("/api/notify")
@CrossOrigin(origins = "*")
public class NotifyController {

    private final NotifyHub hub;
    private final TripTracker tracker;
    private final SimulationService sim;
    private final VehicleRepository vehicleRepository;
    private final RentalRepository rentalRepository;
    private final FriendshipRepository friendshipRepository;
    private final VehicleReviewRepository reviewRepository;
    private final TrafficService trafficService;

    public NotifyController(NotifyHub hub, TripTracker tracker, SimulationService sim, VehicleRepository vehicleRepository,
                            RentalRepository rentalRepository, FriendshipRepository friendshipRepository,
                            VehicleReviewRepository reviewRepository, TrafficService trafficService) {
        this.hub = hub;
        this.tracker = tracker;
        this.sim = sim;
        this.vehicleRepository = vehicleRepository;
        this.rentalRepository = rentalRepository;
        this.friendshipRepository = friendshipRepository;
        this.reviewRepository = reviewRepository;
        this.trafficService = trafficService;
    }

    // ---------- DTOs ----------
    public record WaitingDto(String email, String name, double lat, double lng, String dest, String tag, boolean waving) {}
    public record WaveDto(String email, String name, double lat, double lng, String tag, long ts, double distM, String plate) {}
    public record ParaDto(long id, String email, String name, String plate, double dropLat, double dropLng, double distM, String status, long createdMs) {}
    public record HoldDto(long id, String plate, String byName, String forName, String byEmail, String forEmail, long expiresMs) {}
    public record PingDto(long id, String fromName, String plate, String preset, double lat, double lng, long ts) {}
    public record FriendWaitingDto(String name, String email, double lat, double lng) {}
    public record MemberDto(String email, String name, boolean paid, boolean host) {}
    public record LobbyDto(long rentalId, String hostName, String pickup, String dropoff, int totalFare, int perHead,
                           List<MemberDto> members, int settled, boolean ready, String rentalStatus) {}
    public record InviteDto(long rentalId, String hostName, String pickup, String dropoff, int perHead, int members) {}
    public record ShiftDto(int earned, int fuelTarget, int boundaryTarget, String stage) {}
    public record ReviewDto(long id, String name, int stars, List<String> tags, String comment, long createdMs, String source) {}
    public record ReviewBrief(double avg, int count, long latestId, int latestStars, String latestName, String latestComment) {}
    public record RatingBrief(double avg, int count) {}
    public record ReviewSummary(String plate, double avg, int count, int[] dist, List<ReviewDto> reviews) {}
    public record ReviewReq(String email, String name, String plate, int stars, List<String> tags, String comment) {}

    public record NotifyState(long nowMs, List<WaitingDto> waiting, List<WaveDto> waves, List<ParaDto> paras, ParaDto myPara,
                              List<HoldDto> holds, List<PingDto> kumpare, List<FriendWaitingDto> friendsWaiting,
                              LobbyDto lobby, List<InviteDto> invites, ShiftDto shift, ReviewBrief reviews,
                              Map<String, RatingBrief> ratings,
                              List<TrafficService.TrafficSegmentDto> traffic,
                              List<TrafficService.HabitualAlertDto> habitualAlerts) {}

    public record PresenceReq(String email, String name, double lat, double lng, String route, String dest, String groupTag) {}
    public record WaveReq(String email, String plate) {}
    public record ParaReq(String email, String name, String plate) {}
    public record HoldReq(String byEmail, String byName, String forEmail, String forName, String plate) {}
    public record PingReq(String email, String name, String plate, String route, String preset) {}
    public record ArkilaReq(long rentalId, String email, String name) {}

    private static final List<String> LOBBY_STATUSES = List.of("SEARCHING", "ACCEPTED", "ONGOING");

    private Vehicle findVehicle(String plate) {
        if (plate == null || plate.isBlank()) return null;
        for (Vehicle v : sim.snapshotDepartures()) if (v.getPlate().equalsIgnoreCase(plate)) return v;
        return vehicleRepository.findAll().stream().filter(v -> v.getPlate().equalsIgnoreCase(plate)).findFirst().orElse(null);
    }

    // ---------- Shift progress: Krudo (fuel) -> Boundary -> KITA ----------
    private ShiftDto shiftFor(String plate, String vehicleType) {
        int fuel, boundary;
        String t = vehicleType == null ? "JEEPNEY" : vehicleType.toUpperCase();
        switch (t) {
            case "BUS" -> { fuel = 300; boundary = 700; }
            case "TRICYCLE" -> { fuel = 60; boundary = 150; }
            default -> { fuel = 150; boundary = 400; }
        }
        int earned = tracker.get(plate).shiftEarned;
        String stage = earned < fuel ? "FUEL" : (earned < boundary ? "BOUNDARY" : "KITA");
        return new ShiftDto(earned, fuel, boundary, stage);
    }

    // ---------- Arkila lobby ----------
    private LobbyDto buildLobby(NotifyHub.Lobby l) {
        if (l == null) return null;
        Rental r = rentalRepository.findById(l.rentalId).orElse(null);
        if (r == null || !LOBBY_STATUSES.contains(r.getStatus())) {
            hub.removeLobby(l.rentalId);
            return null;
        }
        List<MemberDto> members = new ArrayList<>();
        int settled = 0;
        synchronized (l) {
            for (NotifyHub.Member m : l.members.values()) {
                members.add(new MemberDto(m.email, m.name, m.paid, m.host));
                if (m.paid) settled++;
            }
        }
        int n = Math.max(1, members.size());
        int perHead = (int) Math.ceil(r.getFareAmount() / (double) n);
        boolean ready = members.size() >= 2 && settled == members.size();
        String host = members.isEmpty() ? r.getCommuterName() : members.get(0).name();
        return new LobbyDto(r.getId(), host, r.getPickupLocation(), r.getDropoffLocation(), r.getFareAmount(), perHead,
                members, settled, ready, r.getStatus());
    }

    @GetMapping("/state")
    public NotifyState state(@RequestParam(defaultValue = "") String email,
                             @RequestParam(defaultValue = "COMMUTER") String role,
                             @RequestParam(defaultValue = "") String plate,
                             @RequestParam(defaultValue = "") String route,
                             @RequestParam(defaultValue = "") String vehicleType) {
        String me = email.trim().toLowerCase();
        boolean driver = "DRIVER".equalsIgnoreCase(role);
        long now = System.currentTimeMillis();

        List<WaitingDto> waiting = new ArrayList<>();
        List<WaveDto> waves = new ArrayList<>();
        List<ParaDto> paras = new ArrayList<>();
        ParaDto myPara = null;
        List<HoldDto> holds = new ArrayList<>();
        List<PingDto> kumpare = new ArrayList<>();
        List<FriendWaitingDto> friendsWaiting = new ArrayList<>();
        LobbyDto lobby = null;
        List<InviteDto> invites = new ArrayList<>();
        ShiftDto shift = null;
        ReviewBrief reviewBrief = null;

        // seat holds: drop the ones whose friend already boarded that vehicle
        List<NotifyHub.Hold> allHolds = hub.holdsSnapshot();
        for (NotifyHub.Hold h : allHolds) {
            String boarded = tracker.boardedPlate(h.forEmail);
            if (boarded != null && boarded.equalsIgnoreCase(h.plate)) { hub.removeHold(h.id); continue; }
            boolean relevant = driver ? h.plate.equalsIgnoreCase(plate) : (h.forEmail.equals(me) || h.byEmail.equals(me));
            if (relevant) holds.add(new HoldDto(h.id, h.plate, h.byName, h.forName, h.byEmail, h.forEmail, h.expiresMs));
        }

        if (driver) {
            Vehicle mine = findVehicle(plate);
            List<NotifyHub.Presence> all = hub.presenceSnapshot();
            for (NotifyHub.Presence p : all) {
                if (tracker.boardedPlate(p.email) != null) continue;   // already inside a vehicle
                boolean sameRoute = !route.isBlank() && route.equals(p.route);
                boolean anyRoute = (p.route == null || p.route.isBlank() || "ALL".equals(p.route))
                        && mine != null && PathUtil.meters(mine.getLat(), mine.getLng(), p.lat, p.lng) <= 1500;
                if (!sameRoute && !anyRoute) continue;
                boolean waving = p.wavePlate != null && p.wavePlate.equalsIgnoreCase(plate) && now - p.waveTs < 25_000;
                waiting.add(new WaitingDto(p.email, p.name, p.lat, p.lng, p.dest == null ? "" : p.dest, p.groupTag == null ? "" : p.groupTag, waving));
                if (waving) {
                    double d = mine == null ? 0 : PathUtil.meters(mine.getLat(), mine.getLng(), p.lat, p.lng);
                    waves.add(new WaveDto(p.email, p.name, p.lat, p.lng, p.groupTag == null ? "" : p.groupTag, p.waveTs, d, plate));
                }
            }
            for (NotifyHub.Para p : hub.parasForPlate(plate)) {
                paras.add(new ParaDto(p.id, p.email, p.name, p.plate, p.lat, p.lng, p.distM, p.status, p.createdMs));
            }
            for (NotifyHub.Ping p : hub.pingsSnapshot()) {
                if (!route.isBlank() && route.equals(p.route) && !p.plate.equalsIgnoreCase(plate)) {
                    kumpare.add(new PingDto(p.id, p.fromName, p.plate, p.preset, p.lat, p.lng, p.ts));
                }
            }
            if (!plate.isBlank()) {
                shift = shiftFor(plate, vehicleType);
                ReviewSummary rs = summaryFor(plate, 1);
                ReviewDto latest = rs.reviews().isEmpty() ? null : rs.reviews().get(0);
                reviewBrief = new ReviewBrief(rs.avg(), rs.count(), latest == null ? 0 : latest.id(),
                        latest == null ? 0 : latest.stars(), latest == null ? "" : latest.name(), latest == null ? "" : latest.comment());
            }
            Rental dr = rentalRepository.findFirstByDriverEmailIgnoreCaseAndStatusInOrderByIdDesc(me, LOBBY_STATUSES).orElse(null);
            if (dr != null) lobby = buildLobby(hub.getLobby(dr.getId()));
        } else {
            NotifyHub.Para p = hub.paraOf(me);
            if (p != null) myPara = new ParaDto(p.id, p.email, p.name, p.plate, p.lat, p.lng, p.distM, p.status, p.createdMs);

            // friends waiting somewhere (beacons)
            Set<String> friendEmails = new HashSet<>();
            for (Friendship f : friendshipRepository.findByUserEmailIgnoreCase(me)) friendEmails.add(f.getFriendEmail().trim().toLowerCase());
            for (NotifyHub.Presence pr : hub.presenceSnapshot()) {
                if (friendEmails.contains(pr.email)) friendsWaiting.add(new FriendWaitingDto(pr.name, pr.email, pr.lat, pr.lng));
            }

            // my lobby: as host of an active rental, or as a joined member
            Rental mine = rentalRepository.findFirstByCommuterEmailIgnoreCaseAndStatusInOrderByIdDesc(me, LOBBY_STATUSES).orElse(null);
            NotifyHub.Lobby l = null;
            if (mine != null) l = hub.lobbyForHost(mine.getId(), mine.getCommuterEmail(), mine.getCommuterName());
            if (l == null) l = hub.lobbyOfMember(me);
            lobby = buildLobby(l);

            // invites: lobbies hosted by my friends (either direction) that I haven't joined
            for (NotifyHub.Lobby other : hub.lobbiesSnapshot()) {
                if (lobby != null && lobby.rentalId() == other.rentalId) continue;
                if (other.members.containsKey(me)) continue;
                boolean friends = friendEmails.contains(other.hostEmail);
                if (!friends) {
                    for (Friendship f : friendshipRepository.findByUserEmailIgnoreCase(other.hostEmail)) {
                        if (f.getFriendEmail().trim().equalsIgnoreCase(me)) { friends = true; break; }
                    }
                }
                if (!friends) continue;
                LobbyDto ld = buildLobby(other);
                if (ld == null || !("SEARCHING".equals(ld.rentalStatus()) || "ACCEPTED".equals(ld.rentalStatus()))) continue;
                invites.add(new InviteDto(ld.rentalId(), ld.hostName(), ld.pickup(), ld.dropoff(), ld.perHead(), ld.members().size()));
            }
        }
        return new NotifyState(now, waiting, waves, paras, myPara, holds, kumpare, friendsWaiting, lobby, invites, shift, reviewBrief, ratingsByPlate(),
                trafficService.getTrafficSegments(), trafficService.getHabitualAlerts(me));
    }

    @PostMapping("/traffic/cycle")
    public ResponseEntity<?> cycleTraffic(@RequestParam(defaultValue = "") String area) {
        var updated = trafficService.cycleTraffic(area);
        return updated == null ? ResponseEntity.badRequest().build() : ResponseEntity.ok(updated);
    }

    // ---------- Commands ----------
    @PostMapping("/presence")
    public ResponseEntity<Map<String, Object>> presence(@RequestBody PresenceReq r) {
        if (r.email() == null || r.email().isBlank()) return ResponseEntity.badRequest().build();
        hub.upsertPresence(r.email(), r.name() == null ? "Commuter" : r.name(), r.lat(), r.lng(), r.route(), r.dest(), r.groupTag());
        return ResponseEntity.ok(Map.of("ok", true));
    }

    @PostMapping("/wave")
    public ResponseEntity<Map<String, Object>> wave(@RequestBody WaveReq r) {
        if (r.email() == null || r.plate() == null) return ResponseEntity.badRequest().build();
        hub.wave(r.email(), r.plate());
        return ResponseEntity.ok(Map.of("ok", true));
    }

    @PostMapping("/para")
    public ResponseEntity<Map<String, Object>> para(@RequestBody ParaReq r) {
        if (r.email() == null || r.plate() == null) return ResponseEntity.badRequest().build();
        String aboard = tracker.boardedPlate(r.email());
        if (aboard == null || !aboard.equalsIgnoreCase(r.plate())) return ResponseEntity.badRequest().build();
        double[] drop = sim.pointAhead(r.plate(), 200);
        if (drop == null) return ResponseEntity.badRequest().build();
        NotifyHub.Para p = hub.createPara(r.email(), r.name() == null ? "Passenger" : r.name(), r.plate(), drop[0], drop[1]);
        return ResponseEntity.ok(Map.of("ok", true, "id", p.id));
    }

    @PostMapping("/seat/hold")
    public ResponseEntity<Map<String, Object>> hold(@RequestBody HoldReq r) {
        if (r.forEmail() == null || r.plate() == null || r.byEmail() == null) return ResponseEntity.badRequest().build();
        NotifyHub.Hold h = hub.addHold(r.byEmail(), r.byName() == null ? "A friend" : r.byName(), r.forEmail(),
                r.forName() == null ? "Friend" : r.forName(), r.plate());
        return ResponseEntity.ok(Map.of("ok", true, "id", h.id));
    }

    @PostMapping("/kumpare")
    public ResponseEntity<Map<String, Object>> kumpare(@RequestBody PingReq r) {
        Vehicle v = findVehicle(r.plate());
        if (v == null || r.preset() == null) return ResponseEntity.badRequest().build();
        hub.addPing(r.name() == null ? "Kumpare" : r.name(), v.getPlate(), r.route() == null ? v.getRouteName() : r.route(),
                r.preset(), v.getLat(), v.getLng());
        return ResponseEntity.ok(Map.of("ok", true));
    }

    @PostMapping("/arkila/join")
    public ResponseEntity<Map<String, Object>> join(@RequestBody ArkilaReq r) {
        return ResponseEntity.ok(Map.of("ok", hub.join(r.rentalId(), r.email(), r.name() == null ? "Friend" : r.name())));
    }

    @PostMapping("/arkila/leave")
    public ResponseEntity<Map<String, Object>> leave(@RequestBody ArkilaReq r) {
        return ResponseEntity.ok(Map.of("ok", hub.leave(r.rentalId(), r.email())));
    }

    @PostMapping("/arkila/paid")
    public ResponseEntity<Map<String, Object>> paid(@RequestBody ArkilaReq r) {
        return ResponseEntity.ok(Map.of("ok", hub.paid(r.rentalId(), r.email())));
    }

    // ---------- Ratings & reviews ----------
    private static String maskName(String name) {
        if (name == null || name.isBlank()) return "Commuter";
        String[] parts = name.trim().split("\\s+");
        if (parts.length == 1) return parts[0];
        return parts[0] + " " + parts[parts.length - 1].charAt(0) + ".";
    }

    private static List<String> splitTags(String tags) {
        List<String> out = new ArrayList<>();
        if (tags == null || tags.isBlank()) return out;
        for (String t : tags.split("\\|")) if (!t.isBlank()) out.add(t.trim());
        return out;
    }

    /** Newest first. Uses the database; falls back to memory if the table is missing. Includes star ratings from rent trips. */
    private ReviewSummary summaryFor(String plate, int limit) {
        List<ReviewDto> all = new ArrayList<>();
        try {
            for (VehicleReview r : reviewRepository.findByPlateIgnoreCaseOrderByIdDesc(plate)) {
                all.add(new ReviewDto(r.getId(), maskName(r.getReviewerName()), r.getStars(), splitTags(r.getTags()),
                        r.getComment() == null ? "" : r.getComment(), r.getCreatedMs(), "RIDE"));
            }
        } catch (Exception ex) {
            // table not created yet -> use the in-memory fallback
        }
        for (NotifyHub.MemReview r : hub.memReviewsFor(plate)) {
            all.add(new ReviewDto(r.id, maskName(r.name), r.stars, splitTags(r.tags), r.comment == null ? "" : r.comment, r.createdMs, "RIDE"));
        }
        try {
            for (Rental rt : rentalRepository.findAll()) {
                if (rt.getRating() != null && rt.getDriverPlate() != null && rt.getDriverPlate().equalsIgnoreCase(plate)) {
                    all.add(new ReviewDto(-rt.getId(), maskName(rt.getCommuterName()), rt.getRating(), List.of("Rent trip"), "", 0, "RENT"));
                }
            }
        } catch (Exception ignored) { }

        all.sort((a, b) -> Long.compare(b.createdMs() == 0 ? b.id() : b.createdMs(), a.createdMs() == 0 ? a.id() : a.createdMs()));
        int[] dist = new int[5];
        double sum = 0;
        for (ReviewDto r : all) { dist[Math.max(1, Math.min(5, r.stars())) - 1]++; sum += r.stars(); }
        double avg = all.isEmpty() ? 0 : Math.round(sum / all.size() * 10.0) / 10.0;
        List<ReviewDto> page = all.size() > limit ? new ArrayList<>(all.subList(0, limit)) : all;
        return new ReviewSummary(plate, avg, all.size(), dist, page);
    }

    private volatile long ratingsAt = 0;
    private volatile Map<String, RatingBrief> ratingsCache = Map.of();

    /** plate -> average stars + count (ride reviews + rent ratings), cached for 8 seconds. */
    private Map<String, RatingBrief> ratingsByPlate() {
        long now = System.currentTimeMillis();
        if (now - ratingsAt < 8_000) return ratingsCache;
        Map<String, double[]> acc = new java.util.HashMap<>();   // plate -> {sum, count}
        try {
            for (VehicleReview r : reviewRepository.findAll()) {
                double[] a = acc.computeIfAbsent(r.getPlate().toUpperCase(), k -> new double[2]);
                a[0] += r.getStars(); a[1]++;
            }
        } catch (Exception ignored) { }
        try {
            for (Rental rt : rentalRepository.findAll()) {
                if (rt.getRating() == null || rt.getDriverPlate() == null) continue;
                double[] a = acc.computeIfAbsent(rt.getDriverPlate().toUpperCase(), k -> new double[2]);
                a[0] += rt.getRating(); a[1]++;
            }
        } catch (Exception ignored) { }
        for (var e : new ArrayList<>(hub.allMemReviews())) {
            double[] a = acc.computeIfAbsent(e.plate.toUpperCase(), k -> new double[2]);
            a[0] += e.stars; a[1]++;
        }
        Map<String, RatingBrief> out = new java.util.HashMap<>();
        for (var e : acc.entrySet()) out.put(e.getKey(), new RatingBrief(Math.round(e.getValue()[0] / e.getValue()[1] * 10.0) / 10.0, (int) e.getValue()[1]));
        ratingsCache = out;
        ratingsAt = now;
        return out;
    }

    @GetMapping("/reviews")
    public ReviewSummary reviews(@RequestParam String plate, @RequestParam(defaultValue = "60") int limit) {
        return summaryFor(plate, Math.max(1, Math.min(200, limit)));
    }

    @PostMapping("/review")
    public ResponseEntity<Map<String, Object>> review(@RequestBody ReviewReq r) {
        if (r.plate() == null || r.plate().isBlank() || r.stars() < 1 || r.stars() > 5) return ResponseEntity.badRequest().build();
        String comment = r.comment() == null ? "" : r.comment().trim();
        if (comment.length() > 300) comment = comment.substring(0, 300);
        String tags = r.tags() == null ? "" : String.join("|", r.tags().stream().filter(t -> t != null && !t.isBlank()).limit(5).toList());
        String name = r.name() == null ? "Commuter" : r.name();
        try {
            VehicleReview v = new VehicleReview();
            v.setPlate(r.plate().trim().toUpperCase());
            v.setReviewerEmail(r.email());
            v.setReviewerName(name);
            v.setStars(r.stars());
            v.setTags(tags);
            v.setComment(comment);
            v.setCreatedMs(System.currentTimeMillis());
            reviewRepository.save(v);
        } catch (Exception ex) {
            hub.addMemReview(r.plate().trim().toUpperCase(), name, r.stars(), tags, comment);
        }
        return ResponseEntity.ok(Map.of("ok", true));
    }
}
