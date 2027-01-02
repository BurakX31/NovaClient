// Release information is optional. The download link works without this request.
const label = document.getElementById('release-label');
if (label && location.protocol !== 'file:') {
  fetch('https://api.github.com/repos/BurakX31/NovaClient/releases/latest', {
    headers: { Accept: 'application/vnd.github+json' }
  }).then(response => {
    if (!response.ok) throw new Error('Release unavailable');
    return response.json();
  }).then(release => {
    if (typeof release.tag_name === 'string') label.textContent = 'Sürüm ' + release.tag_name.replace(/^v/i, '');
    const assets = Array.isArray(release.assets) ? release.assets : [];
    const launcher = assets.find(asset => asset.name === 'NovaLauncher.exe');
    if (launcher && launcher.browser_download_url) {
      document.querySelectorAll('[data-download]').forEach(link => {
        link.href = launcher.browser_download_url;
      });
    }
  }).catch(() => {});
}
