package com.sakaynect.repository;

import com.sakaynect.model.VehicleReview;
import org.springframework.data.jpa.repository.JpaRepository;

import java.util.List;

public interface VehicleReviewRepository extends JpaRepository<VehicleReview, Long> {
    List<VehicleReview> findByPlateIgnoreCaseOrderByIdDesc(String plate);
}
