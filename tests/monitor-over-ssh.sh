#!/usr/bin/env bash
set -euo pipefail

# Use disposable keys, a loopback server, and a test unit on the CI runner.
account=$(id -un)
test "$account" != root
account_directory=$(getent passwd "$account" | cut -d : -f 6)
directory=$(mktemp -d "$account_directory/.galina-monitor.XXXXXX")
fixture_started=false
cleanup() {
    if [ "$fixture_started" = true ]; then
        sudo systemctl stop 7dtd.service || true
    fi
    if [ -s "$directory/sshd.pid" ]; then
        sudo kill "$(cat "$directory/sshd.pid")" || true
    fi
    rm -rf -- "$directory"
}
trap cleanup EXIT
ssh-keygen -q -t ed25519 -N '' -f "$directory/host_key"
ssh-keygen -q -t ed25519 -N '' -f "$directory/client_key"
printf '[127.0.0.1]:22222 %s\n' "$(cut -d ' ' -f 1,2 "$directory/host_key.pub")" > "$directory/known_hosts"
cat > "$directory/sshd_config" <<CFG
ListenAddress 127.0.0.1
Port 22222
HostKey $directory/host_key
PidFile $directory/sshd.pid
AuthorizedKeysFile $directory/client_key.pub
AllowUsers $account
PermitRootLogin no
PasswordAuthentication no
KbdInteractiveAuthentication no
AllowTcpForwarding no
AllowAgentForwarding no
X11Forwarding no
UsePAM yes
CFG
cat > "$directory/client_config" <<CFG
Host 127.0.0.1
    Port 22222
    UserKnownHostsFile $directory/known_hosts
    GlobalKnownHostsFile /dev/null
CFG
mkdir "$directory/bin"
cat > "$directory/bin/ssh" <<'WRAPPER'
#!/bin/sh
exec /usr/bin/ssh -F "$GALINA_SMOKE_SSH_CONFIG" "$@"
WRAPPER
chmod +x "$directory/bin/ssh"
export GALINA_SMOKE_SSH_CONFIG="$directory/client_config"
export PATH="$directory/bin:$PATH"

sudo install -d -m 0755 /run/sshd
sudo /usr/sbin/sshd -E "$directory/sshd.log" -f "$directory/sshd_config"

if [ "$(systemctl show -p LoadState --value 7dtd.service || true)" != not-found ]; then
    echo "The monitoring fixture requires an unused 7dtd.service name." >&2
    exit 1
fi
dotnet build tests/MonitoringSmoke/MonitoringSmoke.csproj -c Release
dotnet run --project tests/MonitoringSmoke/MonitoringSmoke.csproj -c Release --no-build -- "$account" "$directory/client_key" 'LoadState=not-found'
sudo systemd-run --unit=7dtd.service --property=Type=simple /usr/bin/sleep 60
fixture_started=true
dotnet run --project tests/MonitoringSmoke/MonitoringSmoke.csproj -c Release --no-build -- "$account" "$directory/client_key" 'ActiveState=active'
test "$(sudo grep -c 'Accepted publickey for ' "$directory/sshd.log")" -eq 2
