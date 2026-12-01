#!/bin/bash
# Enter play mode and confirm frames advance.
cd /e/UnityProjects/TraitorInTheCastle
unity command editor set_auto_tick >/dev/null
unity command editor.playmode set_run_in_background >/dev/null 2>&1
unity command editor.playmode start
unity status --until-ready --project-path . --format json >/dev/null
unity command job wait -- --condition '{"member":"UnityEngine.Time.frameCount","op":"changed"}' --timeout 15 | grep -E "met|framesObserved|timedOut"
