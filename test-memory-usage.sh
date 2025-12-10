#!/bin/bash

# Test script for memory usage of PipelineOrchestrator

set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_PATH="$SCRIPT_DIR/PipelineOrchestrator/PipelineOrchestrator.csproj"
LOG_FILE="/tmp/pipeline-memory-test.log"
MEMORY_LOG="/tmp/pipeline-memory-stats.log"

echo "=== Pipeline Orchestrator Memory Usage Test ==="
echo

# Clean up any existing processes
echo "1. Cleaning up any existing processes..."
pkill -9 -f "PipelineOrchestrator" 2>/dev/null || true
rm -f "$LOG_FILE" "$MEMORY_LOG"
sleep 1

# Start the application
echo "2. Starting application..."
cd "$SCRIPT_DIR"
dotnet run --project "$PROJECT_PATH" > "$LOG_FILE" 2>&1 &
APP_PID=$!
echo "   Started with PID: $APP_PID"

# Wait for application to fully start
echo "3. Waiting for application to start..."
sleep 8

# Check if app is running
if ! ps -p $APP_PID > /dev/null 2>&1; then
    echo "   ERROR: Application failed to start"
    exit 1
fi

echo "   Application is running"

# Monitor memory for 30 seconds
echo "4. Monitoring memory usage for 30 seconds..."
echo "Time,RSS_KB,VSZ_KB,CPU%" > "$MEMORY_LOG"

for i in {1..30}; do
    if ps -p $APP_PID > /dev/null 2>&1; then
        # Get memory stats (RSS in KB, VSZ in KB, CPU%)
        STATS=$(ps -p $APP_PID -o rss=,vsz=,pcpu= | tr -s ' ')
        echo "$i,$STATS" >> "$MEMORY_LOG"
        
        # Show progress every 5 seconds
        if [ $((i % 5)) -eq 0 ]; then
            RSS=$(echo "$STATS" | awk '{print $1}')
            RSS_MB=$((RSS / 1024))
            echo "   ${i}s: RSS = ${RSS_MB} MB"
        fi
    else
        echo "   ERROR: Application crashed at ${i}s"
        kill -9 $APP_PID 2>/dev/null || true
        exit 1
    fi
    sleep 1
done

# Shut down
echo "5. Shutting down application..."
kill -TERM $APP_PID
sleep 3
kill -9 $APP_PID 2>/dev/null || true

# Analyze memory usage
echo
echo "=== Memory Usage Analysis ==="

# Get initial and final memory
INITIAL_RSS=$(awk -F',' 'NR==2 {print $2}' "$MEMORY_LOG")
FINAL_RSS=$(awk -F',' 'NR==31 {print $2}' "$MEMORY_LOG")
MAX_RSS=$(awk -F',' 'NR>1 {print $2}' "$MEMORY_LOG" | sort -n | tail -1)
AVG_RSS=$(awk -F',' 'NR>1 {sum+=$2; count++} END {print int(sum/count)}' "$MEMORY_LOG")

INITIAL_MB=$((INITIAL_RSS / 1024))
FINAL_MB=$((FINAL_RSS / 1024))
MAX_MB=$((MAX_RSS / 1024))
AVG_MB=$((AVG_RSS / 1024))

echo "Initial Memory (RSS): ${INITIAL_MB} MB"
echo "Final Memory (RSS):   ${FINAL_MB} MB"
echo "Maximum Memory (RSS): ${MAX_MB} MB"
echo "Average Memory (RSS): ${AVG_MB} MB"

GROWTH=$((FINAL_RSS - INITIAL_RSS))
GROWTH_MB=$((GROWTH / 1024))
GROWTH_PERCENT=$((GROWTH * 100 / INITIAL_RSS))

echo "Memory Growth:        ${GROWTH_MB} MB (${GROWTH_PERCENT}%)"

echo
if [ $GROWTH_PERCENT -gt 50 ]; then
    echo "WARNING: Significant memory growth detected (>50%)"
    echo "This might indicate a memory leak"
elif [ $GROWTH_PERCENT -gt 20 ]; then
    echo "NOTE: Moderate memory growth detected (>20%)"
    echo "This is likely normal for a warming up application"
else
    echo "✓ Memory usage is stable (growth <20%)"
fi

echo
echo "Detailed stats saved to: $MEMORY_LOG"
echo "Application logs saved to: $LOG_FILE"
