package com.sakaynect.controller;

import com.sakaynect.auth.Account;
import com.sakaynect.auth.AuthFilter;
import com.sakaynect.live.LiveHub;
import com.sakaynect.live.RouteCatalog;
import com.sakaynect.model.RouteStop;
import com.sakaynect.model.Toda;
import com.sakaynect.repository.RouteStopRepository;
import com.sakaynect.repository.TodaRepository;
import com.sakaynect.service.TrafficService;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.server.ResponseStatusException;

import java.util.List;
import java.util.Map;

@RestController
@RequestMapping("/api")
public class TransitController {

    private final RouteCatalog routes;
    private final TodaRepository todas;
    private final RouteStopRepository stops;
    private final TrafficService traffic;
    private final LiveHub hub;

    public TransitController(RouteCatalog routes, TodaRepository todas, RouteStopRepository stops, TrafficService traffic, LiveHub hub) {
        this.routes = routes;
        this.todas = todas;
        this.stops = stops;
        this.traffic = traffic;
        this.hub = hub;
    }

    public record Route(String name, double[][] path, List<RouteStop> stops) {}
    public record Ride(String plate, double lat, double lng) {}

    /** Public because drivers pick their terminal while registering. */
    @GetMapping("/terminals")
    public List<Toda> terminals() { return todas.findAll(); }

    /** Public so the web app can save it for offline use. Roads and stops only, never people or vehicles. */
    @GetMapping("/routes")
    public List<Route> routes() {
        List<RouteStop> all = stops.findAll();
        return routes.all().entrySet().stream().map(e -> new Route(e.getKey(), e.getValue().points(),
                all.stream().filter(s -> e.getKey().equals(s.getRouteName())).toList())).toList();
    }

    @GetMapping("/traffic")
    public List<TrafficService.Corridor> traffic(@RequestAttribute(AuthFilter.ACCOUNT) Account me) {
        return traffic.corridors(me.email());
    }

    @GetMapping("/vehicles/{plate}/eta")
    public LiveHub.Eta eta(@PathVariable String plate, @RequestParam double lat, @RequestParam double lng) {
        return hub.eta(plate, lat, lng);
    }

    @PostMapping("/ride")
    public Map<String, String> board(@RequestAttribute(AuthFilter.ACCOUNT) Account me, @RequestBody Ride ride) {
        String problem = hub.board(me, ride.plate(), ride.lat(), ride.lng());
        if (problem != null) throw new ResponseStatusException(HttpStatus.CONFLICT, problem);
        return Map.of("aboard", ride.plate());
    }

    @DeleteMapping("/ride")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void leave(@RequestAttribute(AuthFilter.ACCOUNT) Account me) { hub.leave(me.id()); }
}
