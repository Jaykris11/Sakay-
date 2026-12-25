package com.sakaynect.live;

import com.fasterxml.jackson.core.type.TypeReference;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.springframework.core.io.ClassPathResource;
import org.springframework.stereotype.Component;

import java.io.IOException;
import java.io.InputStream;
import java.util.LinkedHashMap;
import java.util.Map;

/** Road geometry of the Lipa routes. Generated from OSRM by tools/fetch-routes.mjs, so requests never wait on OSRM. */
@Component
public class RouteCatalog {

    private final Map<String, RoutePath> routes = new LinkedHashMap<>();

    public RouteCatalog(ObjectMapper mapper) throws IOException {
        try (InputStream in = new ClassPathResource("routes.json").getInputStream()) {
            mapper.readValue(in, new TypeReference<Map<String, double[][]>>() {})
                    .forEach((name, pts) -> routes.put(name, new RoutePath(pts)));
        }
    }

    public RoutePath get(String name) { return name == null ? null : routes.get(name); }
    public Map<String, RoutePath> all() { return routes; }
}
