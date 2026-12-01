#!/bin/bash
# usage: shot.sh <Day|Night> <x> <z> <faceX> <faceZ> <file> -- restarts to lobby, starts the given time of day, freezes bots, teleports, captures.
cd /e/UnityProjects/TraitorInTheCastle
R(){ unity command script run -- --file AgentScripts/T.cs --entry "$1" --args "$2" --timeout 60 2>&1 | grep -E "^result|error" | cut -c1-240; }
unity command script eval 'GameManager.I.Restart(); return "reload";' >/dev/null
unity command job wait -- --condition '{"member":"UnityEngine.Time.timeSinceLevelLoad","op":"greaterThan","value":0.5}' --timeout 15 >/dev/null
R T3.Start "[\"$1\"]"
R T.Bots '[true]' >/dev/null
R T.Tp "[$2,$3,$4,$5]"
unity command job wait -- --condition '{"member":"UnityEngine.Time.timeSinceLevelLoad","op":"greaterThan","value":2.5}' --timeout 15 >/dev/null
unity command capture game_view -- --source screen --output-path "Screenshots/$6" | grep savedPath
