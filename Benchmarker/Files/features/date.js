// Date: construction, parsing, getters and setters, formatting.
function run() {
    let total = 0;
    const base = Date.UTC(2026, 0, 1);
    for (let i = 0; i < 5000; i++) {
        const d = new Date(base + i * 3600000);
        total += d.getUTCFullYear() + d.getUTCMonth() + d.getUTCDate() + d.getUTCHours() + d.getUTCDay();
        const iso = d.toISOString();
        total += iso.length + Date.parse(iso) % 1000;
        d.setUTCDate(d.getUTCDate() + 1);
        total += d.getUTCDate();
        if (i % 10 === 0) total += new Date(2026, i % 12, 1).getMonth() + JSON.stringify(d).length + d.toUTCString().length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "10522084")
        throw new Error('wrong result: ' + actual);
}
