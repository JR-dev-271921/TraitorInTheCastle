#!/bin/bash
# usage: knights_shot.sh <file.png> [Day|Night] -- play, start a match, gather the frozen bots round the player, close-up shot.
cd /e/UnityProjects/TraitorInTheCastle
R(){ unity command script run --file AgentScripts/T.cs --entry "$1" --args "$2" --project-path . --timeout 60 2>&1 | grep -E "^result|error" | cut -c1-200; }
bash AgentScripts/play.sh >/dev/null
R T3.Start "[\"${2:-Day}\"]"
R T.Bots '[true]' >/dev/null
R T.Tp '[0,-6,0,1]' >/dev/null
R T.BotNear '["Sir Roland",-2,1.5]' >/dev/null; R T.BotNear '["Lady Mira",2,1.5]' >/dev/null
R T.BotNear '["Brother Tuck",-1.2,3.2]' >/dev/null; R T.BotNear '["Squire Ned",1.2,3.2]' >/dev/null
R T.BotNear '["Dame Elsa",0,4.5]' >/dev/null
unity command job wait --condition '{"member":"UnityEngine.Time.timeSinceLevelLoad","op":"greaterThan","value":5}' --timeout 20 >/dev/null
unity command script run --file AgentScripts/CloseShot.cs --entry CloseShot.Shot --args "[0,1.6,-10.5, 0,1.0,-3.5, 40, \"$1\"]" --project-path . 2>&1 | grep -E "result|error"
