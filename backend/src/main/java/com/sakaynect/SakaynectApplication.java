package com.sakaynect;

import com.sakaynect.repository.UserRepository;
import org.springframework.boot.CommandLineRunner;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.context.annotation.Bean;
import org.springframework.scheduling.annotation.EnableScheduling;
import org.springframework.security.crypto.bcrypt.BCryptPasswordEncoder;

import java.util.List;

@SpringBootApplication
@EnableScheduling
public class SakaynectApplication {

    public static void main(String[] args) {
        SpringApplication.run(SakaynectApplication.class, args);
    }

    @Bean
    public BCryptPasswordEncoder passwordEncoder() {
        return new BCryptPasswordEncoder();
    }

    @Bean
    public CommandLineRunner ensureDemoPasswords(UserRepository userRepository, BCryptPasswordEncoder encoder) {
        return args -> {
            List<String> demoEmails = List.of(
                "juan@sakay.ph", "ana@sakay.ph", "marco@sakay.ph", "bea@sakay.ph", "carlo@sakay.ph",
                "kuya.jun@sakay.ph", "mang.ed@sakay.ph",
                "kuya.rico@sakay.ph", "mang.noel@sakay.ph",
                "kuya.ben@sakay.ph", "manong.lito@sakay.ph",
                "kuya.dan@sakay.ph", "manong.rey@sakay.ph",
                "ate.liza@sakay.ph", "ate.may@sakay.ph"
            );
            String encoded = encoder.encode("password123");
            for (String email : demoEmails) {
                userRepository.findByEmailIgnoreCase(email).ifPresent(user -> {
                    if (!encoder.matches("password123", user.getPasswordHash())) {
                        user.setPasswordHash(encoded);
                        userRepository.save(user);
                    }
                });
            }
        };
    }
}
