async ({ sources, names, size, columns, existing }) => {
    const canvas = document.createElement('canvas');
    const variantHeight = Math.ceil(names.length / columns) * size;
    canvas.width = columns * size;
    canvas.height = 2 * variantHeight;
    const context = canvas.getContext('2d', { willReadFrequently: true });

    function drawTile(image, x, y, ink, name) {
        context.drawImage(image, x, y, size, size);
        const pixels = context.getImageData(x, y, size, size);
        const data = pixels.data;
        let visible = false;
        for (let i = 0; i < data.length; i += 4) {
            if (data[i + 3] === 0) continue;
            data[i + 3] = data[i] * data[i + 3] / 255;
            data[i] = ink[0];
            data[i + 1] = ink[1];
            data[i + 2] = ink[2];
            if (data[i + 3] > 0) visible = true;
        }
        if (!visible) throw new Error('Empty tile for ' + name);
        context.putImageData(pixels, x, y);
    }

    for (const [index, svg] of sources.entries()) {
        const x = index % columns * size;
        const y = Math.floor(index / columns) * size;
        const image = new Image();
        image.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
        await image.decode();
        drawTile(image, x, y, [10, 49, 86], names[index]);
        drawTile(image, x, y + variantHeight, [255, 255, 255], names[index]);
    }

    const png = canvas.toDataURL('image/png').split(',')[1];
    if (existing !== null && existing !== png) {
        const read = async base64 => {
            const image = new Image();
            image.src = 'data:image/png;base64,' + base64;
            await image.decode();
            if (image.width !== canvas.width || image.height !== canvas.height)
                throw new Error('Unexpected image dimensions');
            context.clearRect(0, 0, canvas.width, canvas.height);
            context.drawImage(image, 0, 0);
            return context.getImageData(0, 0, canvas.width, canvas.height).data;
        };
        const before = await read(existing);
        const after = await read(png);
        if (!after.every((value, i) => value === before[i])) return null;
    }
    return png;
}
