// Number formatting and parsing, Math functions.
function run() {
    let total = 0, length = 0;
    for (let i = 1; i < 30000; i++) {
        const x = i / 7;
        length += x.toFixed(2).length + x.toPrecision(5).length + i.toString(16).length + x.toString().length;
        length += (i * 1e10).toExponential(3).length;
        total += parseInt('ff', 16) + parseFloat('3.25e2') + Number('42') + Number.parseFloat('1.5');
        total += Math.floor(Math.sqrt(i)) + Math.round(Math.sin(i) * 100) + Math.trunc(Math.log2(i)) + Math.sign(-i);
        total += Math.hypot(3, 4) + Math.clz32(i) + Math.imul(i, 3) % 7 + Math.fround(1.1) * 0 + Math.cbrt(27);
        total += Number.isInteger(x) ? 1 : 0;
    }
    total += Math.max(1e-9, 0.1) + Math.f16round(1.337) * 0;
    return [Math.round(total), length];
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "[23387919,1235693]")
        throw new Error('wrong result: ' + actual);
}
