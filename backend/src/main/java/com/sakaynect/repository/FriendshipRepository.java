package com.sakaynect.repository;

import com.sakaynect.model.Friendship;
import org.springframework.data.jpa.repository.JpaRepository;

import java.util.List;

public interface FriendshipRepository extends JpaRepository<Friendship, Long> {
    List<Friendship> findByUserEmailIgnoreCase(String userEmail);
}
