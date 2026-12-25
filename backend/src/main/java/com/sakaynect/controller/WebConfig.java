package com.sakaynect.controller;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Configuration;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.servlet.config.annotation.CorsRegistry;
import org.springframework.web.servlet.config.annotation.WebMvcConfigurer;

/** What the website may read from a browser, and the uptime check. */
@Configuration
public class WebConfig implements WebMvcConfigurer {

    private final String[] origins;

    public WebConfig(@Value("${komyut.web-origins}") String[] origins) { this.origins = origins; }

    @Override
    public void addCorsMappings(CorsRegistry registry) {
        // shortcut: only the public, read-only data; add the signed-in endpoints when the website gets a login
        for (String path : new String[]{"/health", "/api/health", "/api/routes", "/api/terminals"})
            registry.addMapping(path).allowedOrigins(origins).allowedMethods("GET");
    }

    /** Touches nothing else, so an uptime monitor costs almost nothing. */
    @RestController
    static class Health {
        @GetMapping("/health")
        public String health() { return "OK"; }
    }
}
