window.scrollToNav = (page) => {
    let navItems = document.getElementsByTagName('a');
    let navItem = Array.from(navItems).find(i => i.href.endsWith(page));
    if (navigator.userAgent.indexOf('Firefox') === -1) {
        // only do this when not in FireFox
        navItem?.scrollIntoViewIfNeeded();
    } else {
        if (!elementIsVisible(navItem)) {
            navItem.scrollIntoView();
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

    // Find the visible code block (light or dark theme)
    const lightTheme = wrapper.querySelector('.code-light-theme');
    const darkTheme = wrapper.querySelector('.code-dark-theme');

    // Determine which theme is currently visible
    const visibleTheme = window.getComputedStyle(lightTheme).display !== 'none' ? lightTheme : darkTheme;
    const codeElement = visibleTheme.querySelector('pre');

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
