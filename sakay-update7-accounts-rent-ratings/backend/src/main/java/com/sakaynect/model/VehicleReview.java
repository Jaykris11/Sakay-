package com.sakaynect.model;

import jakarta.persistence.*;

/** A commuter's rating + comment for a vehicle after getting off. */
@Entity
@Table(name = "vehicle_reviews")
public class VehicleReview {
    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @Column(nullable = false)
    private String plate;

    @Column(name = "reviewer_email")
    private String reviewerEmail;

    @Column(name = "reviewer_name")
    private String reviewerName;

    @Column(nullable = false)
    private int stars;

    @Column
    private String tags;

    @Column
    private String comment;

    @Column(name = "created_ms", nullable = false)
    private long createdMs;

    public VehicleReview() {}

    public Long getId() { return id; }
    public String getPlate() { return plate; }
    public void setPlate(String plate) { this.plate = plate; }
    public String getReviewerEmail() { return reviewerEmail; }
    public void setReviewerEmail(String reviewerEmail) { this.reviewerEmail = reviewerEmail; }
    public String getReviewerName() { return reviewerName; }
    public void setReviewerName(String reviewerName) { this.reviewerName = reviewerName; }
    public int getStars() { return stars; }
    public void setStars(int stars) { this.stars = stars; }
    public String getTags() { return tags; }
    public void setTags(String tags) { this.tags = tags; }
    public String getComment() { return comment; }
    public void setComment(String comment) { this.comment = comment; }
    public long getCreatedMs() { return createdMs; }
    public void setCreatedMs(long createdMs) { this.createdMs = createdMs; }
}
