#!/bin/sh
# Installed root-owned by setup-server.sh. Never reconstruct ExecStart (it can
# include credentials and custom arguments). Only manage our own drop-in.
set -eu
unit=rdr2coop-relay.service
dir=/etc/systemd/system/$unit.d
file=$dir/60-rdr2coop-voice.conf
case "${1:-}" in
  status)
    if [ -f "$file" ]; then
      if grep -qx 'Environment=RDR2COOP_MUMBLE=on' "$file"; then exit 30; fi
      grep -qx 'Environment=RDR2COOP_MUMBLE=off' "$file" || exit 25
    elif systemctl show -p ExecStart --value "$unit" | grep -Eq '(^|[[:space:]])--mumble([[:space:];]|$)'; then
      exit 30
    fi
    exit 31;;
  on|off) ;;
  *) exit 25;;
esac
[ "$(id -u)" = 0 ] || exit 26
exec 9>/run/rdr2coop-voice.lock
flock -n 9 || exit 26
if [ "$1" = on ]; then
  command -v mumble-server >/dev/null && command -v openssl >/dev/null || exit 32
  if systemctl is-active --quiet mumble-server.service; then exit 33; fi
fi
mkdir -p "$dir"
tmp=$(mktemp -d "$dir/.voice.XXXXXX")
trap 'rm -rf "$tmp"' EXIT
if [ -f "$file" ]; then cp -p "$file" "$tmp/old"; fi
{
  echo '[Service]'
  echo "Environment=RDR2COOP_MUMBLE=$1"
  if [ "$1" = on ]; then
    echo 'TasksMax=64'
    echo 'MemoryMax=256M'
    echo 'RestrictAddressFamilies=AF_INET AF_INET6 AF_UNIX AF_NETLINK'
    echo 'SystemCallFilter=sched_setscheduler'
  fi
} > "$tmp/new"
chmod 644 "$tmp/new"
running=no
if systemctl is-active --quiet "$unit"; then running=yes; fi
mv "$tmp/new" "$file"
apply() {
  systemctl daemon-reload || return 1
  [ "$running" = yes ] || return 0
  systemctl restart "$unit" || return 1
  sleep 2
  systemctl is-active --quiet "$unit"
}
if ! apply; then
  if [ -f "$tmp/old" ]; then mv "$tmp/old" "$file"; else rm -f "$file"; fi
  apply || exit 34
  exit 26
fi
if [ "$1" = on ]; then exit 30; fi
exit 31
