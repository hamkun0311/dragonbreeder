#!/bin/sh
set -eu
umask 077

# OrbStack may not add its CLI directory to PATH in an SSH session.
PATH="$PATH:$HOME/.orbstack/bin:/opt/homebrew/bin:/usr/local/bin"
export PATH

container=dragonbreeder-dev-postgres
volume=dragonbreeder-dev-postgres-data
port=15432
config_dir="$HOME/.config/dragonbreeder-dev"
env_file="$config_dir/postgres.env"

orb_docker() {
    docker --context orbstack "$@"
}

command -v docker >/dev/null || { echo 'OrbStack Docker CLI is unavailable.' >&2; exit 1; }
orb_docker info --format '{{.ServerVersion}}' >/dev/null

if [ ! -f "$env_file" ]; then
    if orb_docker volume inspect "$volume" >/dev/null 2>&1 ||
       orb_docker container inspect "$container" >/dev/null 2>&1; then
        echo "Restore $env_file before using the existing PostgreSQL data." >&2
        exit 1
    fi
    mkdir -p "$config_dir"
    password=$(/usr/bin/openssl rand -hex 32)
    (set -C; printf 'POSTGRES_USER=dragonbreeder_dev\nPOSTGRES_DB=dragonbreeder_dev\nPOSTGRES_PASSWORD=%s\n' "$password" > "$env_file")
fi
chmod 600 "$env_file"

if owner=$(orb_docker container inspect --format '{{index .Config.Labels "com.dragonbreeder.environment"}}' "$container" 2>/dev/null); then
    if [ "$owner" != development ]; then
        echo "Container name is already in use: $container" >&2
        exit 1
    fi
    orb_docker start "$container" >/dev/null
else
    orb_docker run --detach --name "$container" --label com.dragonbreeder.environment=development \
        --restart unless-stopped --env-file "$env_file" \
        --publish "127.0.0.1:$port:5432" \
        --mount "type=volume,source=$volume,target=/var/lib/postgresql" \
        postgres:18 >/dev/null
fi

if [ "$(orb_docker port "$container" 5432/tcp)" != "127.0.0.1:$port" ]; then
    echo 'The PostgreSQL port mapping differs from the expected loopback address.' >&2
    exit 1
fi

password=$(sed -n 's/^POSTGRES_PASSWORD=//p' "$env_file")
attempt=0
while [ "$attempt" -lt 30 ]; do
    if printf '%s\n' "$password" | orb_docker exec -i "$container" sh -c \
        'IFS= read -r PGPASSWORD; export PGPASSWORD; psql -h 127.0.0.1 -U dragonbreeder_dev -d dragonbreeder_dev -v ON_ERROR_STOP=1 -Atqc "SELECT 1"' \
        >/dev/null 2>&1; then
        printf 'PostgreSQL ready at 127.0.0.1:%s (database: dragonbreeder_dev)\n' "$port"
        printf 'Credentials file on Mac: %s\n' "$env_file"
        exit 0
    fi
    attempt=$((attempt + 1))
    sleep 2
done

echo "PostgreSQL verification failed. Check: docker --context orbstack logs --tail 30 $container" >&2
exit 1
