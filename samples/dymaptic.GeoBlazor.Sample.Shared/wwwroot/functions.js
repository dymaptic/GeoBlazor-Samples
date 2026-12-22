// Keep this file in sync with the site's js/functions.js (GeoBlazor.com/wwwroot/js/functions.js): both copies carry
// the helpers that the site and the samples share, and the two must not drift apart.
window.scrollToNav = (page) => {
    let navItems = document.getElementsByTagName('a');
    let navItem = Array.from(navItems).find(i => i.href.endsWith(page));
    if (navigator.userAgent.indexOf('Firefox') === -1) {
        // only do this when not in FireFox
        navItem?.scrollIntoViewIfNeeded();
    } else {
        // navItem is undefined when the current page has no link for the slug.
        if (navItem && !elementIsVisible(navItem)) {
            navItem?.scrollIntoView();
        }
    }
}

window.loadApiKeyFromLocalStorage = () => {
    return window.localStorage['ArcGISApiKey'];
}

window.saveApiKeyToLocalStorage = (apiKey) => {
    window.localStorage['ArcGISApiKey'] = apiKey;
}


window.getWidth = () => {
    return window.innerWidth || document.documentElement.clientWidth || document.body.clientWidth;
}

window.setWaitCursor = (wait) => {
    if (wait) {
        document.body.style.cursor = 'wait';
    } else {
        document.body.style.cursor = 'default';
    }
}

window.isDarkMode = () => {
    return window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches;
}

function elementIsVisible(item) {

    let eleTop = item.offsetTop;
    let eleBottom = eleTop + item.clientHeight;

    return (eleTop >= 0 && eleBottom <= window.innerHeight);
}

let Core;
let arcGisObjectRefs = {};

window.initializeGeoBlazor = (core) => {
    Core = core;
    arcGisObjectRefs = Core.arcGisObjectRefs;
}

window.copyCode = function(button) {
    const wrapper = button.closest('.code-highlight-wrapper');
    const copyIcon = button.querySelector('.copy-icon');
    const checkIcon = button.querySelector('.check-icon');

    // Find the code block
    const codeElement = wrapper.querySelector('pre');

    if (codeElement) {
        // Get the text content
        const code = codeElement.textContent;

        // Copy to clipboard
        navigator.clipboard.writeText(code).then(() => {
            // Show success feedback
            copyIcon.style.display = 'none';
            checkIcon.style.display = 'block';
            button.classList.add('copied');

            // Reset after 2 seconds
            setTimeout(() => {
                copyIcon.style.display = 'block';
                checkIcon.style.display = 'none';
                button.classList.remove('copied');
            }, 2000);
        }).catch(err => {
            console.error('Failed to copy code:', err);
        });
    }
}

window.initialize = () => {
    window.addEventListener('resize', () => {
        let navmenu = document.querySelector('.navbar__menu-item-container');
        let lowerNav = document.querySelector('#lower-nav-container');
        if (window.hasSmallWidth() && !navmenu.classList.contains('collapse')) {
            navmenu.classList.add('collapse');
        }
        if (window.hasSmallWidth() && !lowerNav.classList.contains('lower-collapse')) {
            lowerNav.classList.add('lower-collapse');
        }
    })
}

window.initialize();

window.hasSmallWidth = function () {
    return window.innerWidth <= 1075;
}

let interceptorsInstalled = false;

window.setInterceptors = (core) => {
    // Every map page calls this once per navigation so the interceptors are in place before its first layer request;
    // installing them again would just stack duplicate interceptors on the same request.
    if (interceptorsInstalled) return;
    interceptorsInstalled = true;
    core.esriConfig.request.interceptors.push({
        before: (params) => {
            let service = getCaseInsensitive(params.requestOptions.query, 'service');
            if (service === 'wfs' || service === 'wms'
                || (!params.url.includes('arcgis')
                    && params.requestOptions?.headers
                    && Object.hasOwn(params.requestOptions.headers, 'accept')
                    && params.requestOptions.headers['accept'].includes('json'))) {
                // Absolute, because the page under /samples must reach the proxy on the same host. The proxy endpoint
                // lives under the samples' route prefix so a host that also serves its own pages can tell them apart.
                let path = params.url.replace(/^https?:\/\//, '');
                params.url = `/samples/proxy?url=${path}`;
            }
        }
    })
}

function getCaseInsensitive(obj, key) {
    if (obj && typeof obj === "object") {
        const lowerKey = key.toLowerCase();
        for (const k in obj) {
            if (k.toLowerCase() === lowerKey) {
                return obj[k].toLowerCase();
            }
        }
    }
    return undefined;
}

// Walks the light DOM and every open shadow root, because ArcGIS map components move slotted widgets into their own
// shadow tree.
function queryComposed(root, selector) {
    const found = root.querySelector(selector);
    if (found) {
        return found;
    }
    for (const element of root.querySelectorAll('*')) {
        const nested = element.shadowRoot ? queryComposed(element.shadowRoot, selector) : null;
        if (nested) {
            return nested;
        }
    }
    return null;
}

// Starts the Editor's multi-feature workflow on the features of the titled layer whose Name is in `names`. The names
// are matched in a query because the layer's OBJECTID values are not the integers the C# side wrote.
window.startMultiFeatureEdit = async (layerTitle, names) => {
    const map = queryComposed(document, 'arcgis-map')?.map;
    const editor = queryComposed(document, 'arcgis-editor');
    const layer = map?.layers.find(l => l.title === layerTitle);
    if (!editor || !layer) {
        throw new Error(`The editor or the "${layerTitle}" layer is not on the page yet. Try again in a moment.`);
    }
    const quoted = names.map(n => `'${n.replaceAll("'", "''")}'`).join(',');
    const objectIds = await layer.queryObjectIds({where: `Name IN (${quoted})`});
    await editor.startUpdateFeaturesWorkflow({layer, objectIds});
};

// The samples nav's category groups are native <details> elements, so they open before the page is interactive. The
// interactive render then replaces the prerendered nav, which would close a group the visitor had opened, so the groups
// the visitor opens are remembered for the tab and restored once the nav is interactive. Only a visitor's click on a
// group's summary counts: the menu also opens groups itself, for the current page and while a search filters the list.
const sampleNavGroupsKey = 'geoblazor-samples-open-groups';

document.addEventListener('click', (event) => {
    const summary = event.target instanceof Element ? event.target.closest('details.nav-group-details > summary') : null;
    if (!summary) return;
    const details = summary.parentElement;
    // The click's default action toggles the group after this listener runs.
    const opening = !details.open;
    const open = new Set(JSON.parse(sessionStorage.getItem(sampleNavGroupsKey) ?? '[]'));
    if (opening) open.add(details.dataset.group); else open.delete(details.dataset.group);
    sessionStorage.setItem(sampleNavGroupsKey, JSON.stringify([...open]));
}, true);

// The list's scroll position goes with the replaced nav too, so a visitor's scroll before interactivity is kept here.
let sampleNavScrollTop = null;

document.addEventListener('scroll', (event) => {
    if (event.target instanceof Element && event.target.id === 'lower-nav-container') {
        sampleNavScrollTop = event.target.scrollTop;
    }
}, true);

// Called once the nav is interactive: reopens the visitor's groups, then puts the list back where the visitor left it,
// or, if they have not scrolled it, brings the current page's link into view.
window.reopenSampleNavGroups = () => {
    const open = new Set(JSON.parse(sessionStorage.getItem(sampleNavGroupsKey) ?? '[]'));
    for (const details of document.querySelectorAll('details.nav-group-details')) {
        if (open.has(details.dataset.group)) details.open = true;
    }
};

window.restoreSampleNav = (currentSlug) => {
    reopenSampleNavGroups();

    const list = document.getElementById('lower-nav-container');
    if (sampleNavScrollTop !== null && list) {
        list.scrollTop = sampleNavScrollTop;
    } else if (currentSlug) {
        scrollToNav(currentSlug);
    }
};

window.showSampleNav = () => {
    document.getElementById('lower-nav-container')?.classList.remove('lower-collapse');
};


// Dismissible status banner shown by the samples WebApp when StatusBannerMessage is configured.
(function () {
    const STATUS_BANNER_KEY = 'gb-status-banner-dismissed';

    function applyBannerState() {
        let banner = document.getElementById('gb-status-banner');
        if (!banner) {
            return;
        }
        try {
            if (sessionStorage.getItem(STATUS_BANNER_KEY) === banner.dataset.message) {
                banner.remove();
            }
        } catch {
            // sessionStorage unavailable (private mode)
        }
    }

    document.addEventListener('click', (e) => {
        let closeButton = e.target.closest('.gb-status-banner-close');
        if (!closeButton) {
            return;
        }
        let banner = closeButton.closest('#gb-status-banner');
        if (!banner) {
            return;
        }
        try {
            sessionStorage.setItem(STATUS_BANNER_KEY, banner.dataset.message);
        } catch {
            // sessionStorage unavailable (private mode)
        }
        banner.remove();
    });

    function registerEnhancedLoad() {
        if (window.Blazor) {
            window.Blazor.addEventListener('enhancedload', applyBannerState);
            return true;
        }
        return false;
    }

    document.addEventListener('DOMContentLoaded', () => {
        applyBannerState();
        if (!registerEnhancedLoad()) {
            let attempts = 0;
            let timer = setInterval(() => {
                if (registerEnhancedLoad() || ++attempts > 50) {
                    clearInterval(timer);
                }
            }, 100);
        }
    });
})();
