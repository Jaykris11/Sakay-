package com.sakaynect;

import io.zonky.test.db.postgres.embedded.EmbeddedPostgres;

import java.io.IOException;
import java.io.UncheckedIOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.sql.Connection;
import java.sql.SQLException;

/** Throwaway PostgreSQL built from the same SQL files production uses. */
public final class TestDatabase {
    private static EmbeddedPostgres pg;

    public static synchronized String url() {
        if (pg == null) {
            try {
                pg = EmbeddedPostgres.builder().start();
                run("schema.sql", "migrations/001_komyut.sql", "migrations/002_driver_approval.sql", "migrations/003_ibaan_route.sql", "demo_data.sql", "demo_accounts.sql");
            } catch (IOException e) {
                throw new UncheckedIOException(e);
            }
        }
        return pg.getJdbcUrl("postgres", "postgres");
    }

    public static void run(String... files) {
        try (Connection c = pg.getPostgresDatabase().getConnection()) {
            for (String f : files) c.createStatement().execute(Files.readString(Path.of("../sql", f)));
        } catch (IOException | SQLException e) {
            throw new IllegalStateException(e);
        }
    }
}
