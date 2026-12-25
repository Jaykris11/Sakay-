package com.sakaynect.controller;

import com.sakaynect.auth.Account;
import com.sakaynect.auth.AuthFilter;
import com.sakaynect.auth.RateLimiter;
import com.sakaynect.live.LiveHub;
import com.sakaynect.model.Friendship;
import com.sakaynect.model.User;
import com.sakaynect.repository.FriendshipRepository;
import com.sakaynect.repository.UserRepository;
import org.springframework.http.HttpStatus;
import org.springframework.transaction.support.TransactionTemplate;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.server.ResponseStatusException;

import java.util.*;
import java.util.stream.Collectors;

@RestController
@RequestMapping("/api/friends")
public class FriendController {

    private final FriendshipRepository friendships;
    private final UserRepository users;
    private final RateLimiter limiter;
    private final LiveHub hub;
    private final TransactionTemplate tx;

    public FriendController(FriendshipRepository friendships, UserRepository users, RateLimiter limiter, LiveHub hub, TransactionTemplate tx) {
        this.friendships = friendships;
        this.users = users;
        this.limiter = limiter;
        this.hub = hub;
        this.tx = tx;
    }

    public record Friend(long id, String name, String email, String role, boolean sharing) {}
    public record Friends(List<Friend> friends, List<Friend> incoming, List<Friend> outgoing) {}
    public record AddFriend(String email) {}

    @GetMapping
    public Friends list(@RequestAttribute(AuthFilter.ACCOUNT) Account me) {
        List<User> added = friendships.findAddedBy(me.email()), addedMe = friendships.findWhoAdded(me.email());
        Set<Long> addedIds = ids(added), addedMeIds = ids(addedMe);
        return new Friends(
                view(added.stream().filter(u -> addedMeIds.contains(u.getId())).toList(), true),
                view(addedMe.stream().filter(u -> !addedIds.contains(u.getId())).toList(), false),
                view(added.stream().filter(u -> !addedMeIds.contains(u.getId())).toList(), false));
    }

    private static Set<Long> ids(List<User> list) { return list.stream().map(User::getId).collect(Collectors.toSet()); }

    private static List<Friend> view(List<User> list, boolean accepted) {
        return list.stream().sorted(Comparator.comparing(User::getFullName))
                .map(u -> new Friend(u.getId(), u.getFullName(), u.getEmail(), u.getRole(), accepted && u.isShareWithFriends())).toList();
    }

    /** Sends a request, or accepts one when the other person already added me. */
    @PostMapping
    public Friends add(@RequestAttribute(AuthFilter.ACCOUNT) Account me, @RequestBody AddFriend req) {
        if (!limiter.allow("friend|" + me.id(), 30)) throw new ResponseStatusException(HttpStatus.TOO_MANY_REQUESTS, "Too many requests. Try again in 15 minutes.");
        String email = req.email() == null ? "" : req.email().trim();
        if (email.equalsIgnoreCase(me.email())) throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "That is your own email.");
        User other = users.findByEmailIgnoreCase(email)
                .orElseThrow(() -> new ResponseStatusException(HttpStatus.NOT_FOUND, "No Komyut account uses that email."));
        if (!friendships.existsByUserEmailIgnoreCaseAndFriendEmailIgnoreCase(me.email(), other.getEmail())) {
            Friendship f = new Friendship();
            f.setUserEmail(me.email().toLowerCase());
            f.setFriendEmail(other.getEmail().toLowerCase());
            f.setFriendName(other.getFullName());
            f.setRole(other.getRole());
            friendships.save(f);
        }
        refresh(me, other);
        return list(me);
    }

    /** Unfriends, declines or cancels a request. */
    @DeleteMapping("/{id}")
    public Friends remove(@RequestAttribute(AuthFilter.ACCOUNT) Account me, @PathVariable long id) {
        users.findById(id).ifPresent(other -> {
            tx.executeWithoutResult(s -> friendships.deleteBetween(me.email(), other.getEmail()));
            refresh(me, other);
        });
        return list(me);
    }

    private void refresh(Account me, User other) {
        hub.refreshFriends(me.id(), me.email());
        hub.refreshFriends(other.getId(), other.getEmail());
    }
}
