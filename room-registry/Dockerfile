FROM golang:1.23-alpine AS build
WORKDIR /src
COPY go.mod main.go ./
RUN CGO_ENABLED=0 go build -trimpath -ldflags="-s -w" -o /registry .
FROM alpine:3.22
RUN adduser -D -u 10001 registry
COPY --from=build /registry /usr/local/bin/registry
USER 10001
EXPOSE 8080
ENTRYPOINT ["/usr/local/bin/registry"]
