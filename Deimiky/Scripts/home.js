(function () {
    function startTicker() {
        var numberTrack = document.getElementById('numbers-track');
        var lettersTrack = document.getElementById('letters-track');
        if (!numberTrack || !lettersTrack) return;

        var tracks = [numberTrack, lettersTrack];
        var activeIndex = 0;
        var duration = 20000;
        var startedAt = null;

        tracks.forEach(function (track) { track.style.animation = 'none'; });

        function animate(timestamp) {
            if (startedAt === null) startedAt = timestamp;
            var progress = ((timestamp - startedAt) % duration) / duration;
            var offset = -33.3333 + (progress * 33.3333);
            tracks[activeIndex].style.transform = 'translateX(' + offset + '%)';
            window.requestAnimationFrame(animate);
        }

        window.requestAnimationFrame(animate);

        window.setInterval(function () {
            tracks[activeIndex].classList.add('is-hidden');
            activeIndex = (activeIndex + 1) % tracks.length;
            tracks[activeIndex].classList.remove('is-hidden');
            startedAt = null;
        }, 10000);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', startTicker);
    } else {
        startTicker();
    }
}());
