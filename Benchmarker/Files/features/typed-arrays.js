// Typed arrays, DataView, ArrayBuffer, base64/hex.
function run() {
    let total = 0;
    const floats = new Float64Array(10000);
    const bytes = new Uint8Array(10000);
    const ints = new Int32Array(10000);
    for (let round = 0; round < 20; round++) {
        for (let i = 0; i < floats.length; i++) { floats[i] = i * 0.5; bytes[i] = i; ints[i] = i * round - 5000; }
        let s = 0;
        for (let i = 0; i < floats.length; i++) s += floats[i] + bytes[i] + ints[i];
        total += Math.round(s);
        const view = new DataView(new ArrayBuffer(4000));
        for (let i = 0; i < 1000; i++) view.setInt32(i * 4, i, true);
        for (let i = 0; i < 1000; i++) total += view.getInt32(i * 4, true);
        total += ints.subarray(10, 20).length + floats.slice(0, 100).reduce((a, b) => a + b, 0);
        total += bytes.subarray(0, 300).toBase64().length + Uint8Array.fromHex('00ff10').length;
        total += Array.from(new Uint16Array([3, 1, 2]).sort()).join('').length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "9034509420")
        throw new Error('wrong result: ' + actual);
}
