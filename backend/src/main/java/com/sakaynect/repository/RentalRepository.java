package com.sakaynect.repository;

import com.sakaynect.model.Rental;
import org.springframework.data.jpa.repository.JpaRepository;

import java.util.List;
import java.util.Optional;

public interface RentalRepository extends JpaRepository<Rental, Long> {
    Optional<Rental> findFirstByCommuterEmailIgnoreCaseAndStatusInOrderByIdDesc(String commuterEmail, List<String> statuses);
    Optional<Rental> findFirstByDriverEmailIgnoreCaseAndStatusInOrderByIdDesc(String driverEmail, List<String> statuses);
    Optional<Rental> findFirstByVehicleTypeIgnoreCaseAndStatusOrderByIdDesc(String vehicleType, String status);
}
