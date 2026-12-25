package com.sakaynect.auth;

import com.sakaynect.model.User;

/** The signed-in user, as resolved from the bearer token. */
public record Account(long id, String email, String fullName, String role, boolean driverVerified,
                      boolean shareWithFriends, boolean shareWithDrivers) {

    static Account of(User u) {
        return new Account(u.getId(), u.getEmail(), u.getFullName(), u.getRole(), u.isDriverVerified(),
                u.isShareWithFriends(), u.isShareWithDrivers());
    }

    public boolean isDriver() { return "DRIVER".equals(role); }
}
