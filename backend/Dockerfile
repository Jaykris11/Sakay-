FROM maven:3.9-eclipse-temurin-17 AS build
WORKDIR /app
COPY pom.xml .
RUN mvn -q -B dependency:go-offline
COPY src src
RUN mvn -q -B package -DskipTests

FROM eclipse-temurin:17-jre
WORKDIR /app
COPY --from=build /app/target/komyut-backend-*.jar app.jar
RUN useradd --system komyut
USER komyut
# Measured: Java uses about 170 MB outside the heap, so 256 MB of heap stays under the 512 MB of a free server (384 would not).
# On a bigger server, override JAVA_OPTS (for example -Xmx1g) instead of editing this file.
ENV PORT=8080 JAVA_OPTS="-Xmx256m -XX:+UseSerialGC -XX:TieredStopAtLevel=1"
EXPOSE 8080
CMD ["sh", "-c", "exec java $JAVA_OPTS -jar app.jar"]
