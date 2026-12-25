package com.sakaynect.auth;

import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

import java.io.IOException;
import java.util.Set;

/** Every /api endpoint needs a session unless it is listed here. */
@Component
public class AuthFilter extends OncePerRequestFilter {

    public static final String ACCOUNT = "account";
    private static final Set<String> PUBLIC = Set.of("/api/health", "/api/auth/login", "/api/auth/register", "/api/terminals", "/api/routes");

    private final SessionService sessions;

    public AuthFilter(SessionService sessions) { this.sessions = sessions; }

    @Override
    protected boolean shouldNotFilter(HttpServletRequest req) {
        String path = req.getServletPath();
        return !path.startsWith("/api/") || PUBLIC.contains(path);
    }

    @Override
    protected void doFilterInternal(HttpServletRequest req, HttpServletResponse res, FilterChain chain) throws ServletException, IOException {
        Account a = sessions.resolve(req.getHeader("Authorization"));
        if (a == null) {
            res.setStatus(401);
            res.setContentType("application/json");
            res.getWriter().write("{\"message\":\"Please log in again.\"}");
            return;
        }
        req.setAttribute(ACCOUNT, a);
        chain.doFilter(req, res);
    }
}
