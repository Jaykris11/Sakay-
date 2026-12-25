package com.sakaynect.repository;

import com.sakaynect.model.Vehicle;
import org.springframework.data.jpa.repository.JpaRepository;

import java.util.Optional;

public interface VehicleRepository extends JpaRepository<Vehicle, Long> {
    boolean existsByPlateIgnoreCase(String plate);
    Optional<Vehicle> findFirstByDriverEmailIgnoreCase(String driverEmail);
}
