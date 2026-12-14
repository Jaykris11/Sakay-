package com.sakaynect.model;

import jakarta.persistence.*;

@Entity
@Table(name = "friendships")
public class Friendship {
    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @Column(name = "user_email", nullable = false)
    private String userEmail;

    @Column(name = "friend_email", nullable = false)
    private String friendEmail;

    @Column(name = "friend_name", nullable = false)
    private String friendName;

    @Column(nullable = false)
    private String role;

    @Column(name = "riding_vehicle_plate")
    private String ridingVehiclePlate;

    public Friendship() {}

    public Long getId() { return id; }
    public String getUserEmail() { return userEmail; }
    public void setUserEmail(String userEmail) { this.userEmail = userEmail; }
    public String getFriendEmail() { return friendEmail; }
    public void setFriendEmail(String friendEmail) { this.friendEmail = friendEmail; }
    public String getFriendName() { return friendName; }
    public void setFriendName(String friendName) { this.friendName = friendName; }
    public String getRole() { return role; }
    public void setRole(String role) { this.role = role; }
    public String getRidingVehiclePlate() { return ridingVehiclePlate; }
    public void setRidingVehiclePlate(String ridingVehiclePlate) { this.ridingVehiclePlate = ridingVehiclePlate; }
}
