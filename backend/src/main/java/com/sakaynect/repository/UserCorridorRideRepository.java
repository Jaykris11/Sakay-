package com.sakaynect.repository;

import com.sakaynect.model.UserCorridorRide;
import org.springframework.data.jpa.repository.JpaRepository;

import java.util.List;
import java.util.Optional;

public interface UserCorridorRideRepository extends JpaRepository<UserCorridorRide, Long> {
    List<UserCorridorRide> findByUserEmailIgnoreCase(String userEmail);
    Optional<UserCorridorRide> findByUserEmailIgnoreCaseAndAreaNameIgnoreCase(String userEmail, String areaName);
}
