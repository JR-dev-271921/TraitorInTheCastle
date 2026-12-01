#!/bin/bash
# usage: stats_tour.sh <Day|Night> <prefix> -- restarts, starts the match, freezes bots, visits 8 rooms and prints Stats per room.
cd /e/UnityProjects/TraitorInTheCastle
R(){ unity command script run -- --file AgentScripts/T.cs --entry "$1" --args "$2" --timeout 60 2>&1 | grep -E "^result|error" | cut -c1-200; }
unity command script eval -- --code 'GameManager.I.Restart(); return "r";' >/dev/null
unity command job wait -- --condition '{"member":"UnityEngine.Time.timeSinceLevelLoad","op":"greaterThan","value":0.5}' --timeout 15 >/dev/null
R T3.Start "[\"$1\"]" >/dev/null; R T.Bots '[true]' >/dev/null
t=3
for room in "Courtyard 0 -8" "GreatHall 0 44" "Kitchen -50 40" "Library 47 47" "Chapel 48 0" "Dungeon -56 -92" "Gatehouse 1 -39" "Stables -27 -46"; do
  set -- $room
  R T.Tp "[$2,$3,$2,$(( $3 + 5 ))]" >/dev/null
  t=$((t+4)); unity command job wait -- --condition "{\"member\":\"UnityEngine.Time.timeSinceLevelLoad\",\"op\":\"greaterThan\",\"value\":$t}" --timeout 30 >/dev/null
  echo "$1: $(unity command script eval -- --file AgentScripts/Stats.cs 2>&1 | tail -1)"
done
