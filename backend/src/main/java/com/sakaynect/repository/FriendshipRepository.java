package com.sakaynect.repository;

import com.sakaynect.model.Friendship;
import com.sakaynect.model.User;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Modifying;
import org.springframework.data.jpa.repository.Query;

import java.util.List;

/** A row means "user_email added friend_email". Two people are friends only when both rows exist; one row is a request. */
public interface FriendshipRepository extends JpaRepository<Friendship, Long> {

    @Query("SELECT u.id FROM User u JOIN Friendship a ON LOWER(a.friendEmail) = LOWER(u.email) AND LOWER(a.userEmail) = LOWER(:email) "
            + "JOIN Friendship b ON LOWER(b.userEmail) = LOWER(u.email) AND LOWER(b.friendEmail) = LOWER(:email)")
    List<Long> findMutualFriendIds(String email);

    @Query("SELECT u FROM User u WHERE LOWER(u.email) IN (SELECT LOWER(f.friendEmail) FROM Friendship f WHERE LOWER(f.userEmail) = LOWER(:email))")
    List<User> findAddedBy(String email);

    @Query("SELECT u FROM User u WHERE LOWER(u.email) IN (SELECT LOWER(f.userEmail) FROM Friendship f WHERE LOWER(f.friendEmail) = LOWER(:email))")
    List<User> findWhoAdded(String email);

    boolean existsByUserEmailIgnoreCaseAndFriendEmailIgnoreCase(String userEmail, String friendEmail);

    @Modifying
    @Query("DELETE FROM Friendship f WHERE (LOWER(f.userEmail) = LOWER(:a) AND LOWER(f.friendEmail) = LOWER(:b)) "
            + "OR (LOWER(f.userEmail) = LOWER(:b) AND LOWER(f.friendEmail) = LOWER(:a))")
    void deleteBetween(String a, String b);
}
