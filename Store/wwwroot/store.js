const header = document.querySelector('.home header');
if (header) {
    const updateHeader = () => header.classList.toggle('at-top', window.scrollY < window.innerHeight / 2);
    updateHeader();
    window.addEventListener('scroll', updateHeader, { passive: true });
}

const photos = document.querySelectorAll('.thumbs button');
photos.forEach(button => button.addEventListener('click', () => {
    document.querySelector('#photo').src = button.querySelector('img').src;
    photos.forEach(item => item.setAttribute('aria-pressed',String(item === button)));
}));
const modal = document.querySelector('dialog');
document.querySelector('#care')?.addEventListener('click', () => modal.showModal());
modal?.addEventListener('click', e => {
    if (e.target === modal) modal.close();
});

// Keep the native disclosure behavior when JavaScript or motion is disabled.
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
document.querySelectorAll('#faq details').forEach(item => {
    const summary = item.querySelector('summary');
    const answer = item.querySelector('p');
    let animation;
    summary.addEventListener('click', event => {
        if (reducedMotion.matches || !answer.animate) {
            animation?.cancel();
            item.classList.remove('closing');
            return;
        }
        event.preventDefault();
        const opening = !item.open || item.classList.contains('closing');
        const height = item.open ? answer.getBoundingClientRect().height : 0;
        const opacity = item.open ? getComputedStyle(answer).opacity : 0;
        animation?.cancel();
        item.open = true;
        item.classList.toggle('closing', !opening);
        const target = opening ? answer.getBoundingClientRect().height : 0;
        animation = answer.animate([
            { height: height + 'px', opacity },
            { height: target + 'px', opacity: opening ? 1 : 0 }
        ], { duration: 360, easing: 'cubic-bezier(.22,.7,.25,1)' });
        animation.onfinish = () => {
            item.open = opening;
            item.classList.remove('closing');
        };
    });
});
