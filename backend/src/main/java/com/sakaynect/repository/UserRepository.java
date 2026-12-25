package com.sakaynect.repository;

import com.sakaynect.model.User;
import org.springframework.data.jpa.repository.JpaRepository;

import java.util.List;
import java.util.Optional;

public interface UserRepository extends JpaRepository<User, Long> {
    Optional<User> findByEmailIgnoreCase(String email);
    List<User> findByRoleOrderByCreatedAtDesc(String role);
    boolean existsByEmailIgnoreCase(String email);
}
