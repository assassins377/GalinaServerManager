# Read-only sampling protocol. EOF closes the monitoring session.
export LC_ALL=C

collect_sample() {
    awk '/^cpu / {print "CPU1", $2,$3,$4,$5,$6,$7,$8,$9; exit}' /proc/stat
    sleep 1
    awk '/^cpu / {print "CPU2", $2,$3,$4,$5,$6,$7,$8,$9; exit}' /proc/stat
    awk '/^(MemTotal|MemAvailable|SwapTotal|SwapFree):/ {print $1,$2}' /proc/meminfo

    printf '%s\n' SERVICE
    status=0
    service=$(systemctl show -p LoadState -p ActiveState -p SubState -p MainPID -p ActiveEnterTimestamp -- 7dtd.service) || status=$?
    printf '%s\n' "$service"
    if [ "$status" -ne 0 ]; then
        printf '%s\n' "$service" | grep -qx 'LoadState=not-found' || return "$status"
    fi

    printf '%s\n' DISK
    df -h /
    printf '%s\n' LOAD
    uptime
}

while IFS= read -r request; do
    [ "$request" = sample ] || exit 2
    printf '%s\n' GALINA_MONITOR_BEGIN || exit 1
    (set -e; collect_sample) 2>&1
    printf 'GALINA_MONITOR_END %s\n' "$?" || exit 1
done
