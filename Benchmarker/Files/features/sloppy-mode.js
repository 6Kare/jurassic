// Non-strict code: with statements, the arguments object (mapped), call/apply/bind, labeled
// statements, switch, global variable access.
var globalCounter = 0;
function sum() { var s = 0; for (var i = 0; i < arguments.length; i++) s += arguments[i]; return s; }
function mapped(a) { arguments[0] = a * 2; return a; }
function run() {
    var total = 0;
    var context = { x: 1, y: 2 };
    for (var i = 0; i < 15000; i++) {
        with (context) { total += x + y; }
        total += sum(1, 2, 3, i % 5) + mapped(i % 3);
        total += sum.call(null, 1, 2) + sum.apply(null, [3, 4]) + sum.bind(null, 5)(6);
        globalCounter++;
        switch (i % 4) { case 0: total += 1; break; case 1: total += 2; case 2: total += 3; break; default: total += 4; }
        outer: for (var a = 0; a < 3; a++) { for (var b = 0; b < 3; b++) { if (b === 2) continue outer; if (a === 2) break outer; total += 1; } }
        var k = 0; do { k++; } while (k < 3); total += k;
    }
    return total + globalCounter;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "678750")
        throw new Error('wrong result: ' + actual);
}
