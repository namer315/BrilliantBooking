window.setDarkMode = function (enabled) {
    document.documentElement.classList.toggle('dark', enabled);
};

window.setCookie = function (name, value, days = 30) {
    const maxAge = Math.max(0, Math.floor(days * 24 * 60 * 60));
    const secure = location.protocol === 'https:' ? '; Secure' : '';

    document.cookie = `${encodeURIComponent(name)}=${encodeURIComponent(value)}; path=/; max-age=${maxAge}; SameSite=Strict${secure}`;
};

window.getCookie = function (name) {
    const prefix = encodeURIComponent(name) + '=';
    const parts = document.cookie ? document.cookie.split('; ') : [];

    for (const part of parts) {
        if (part.startsWith(prefix)) {
            return decodeURIComponent(part.substring(prefix.length));
        }
    }

    return null;
};

window.removeCookie = function (name) {
    document.cookie = `${encodeURIComponent(name)}=; path=/; max-age=0; SameSite=Strict${location.protocol === 'https:' ? '; Secure' : ''}`;
};

window.mySpotFavorites = {
    key: 'my-spot:favorites',
    get: function () {
        try {
            const value = localStorage.getItem(this.key);
            const parsed = value ? JSON.parse(value) : [];
            return Array.isArray(parsed) ? parsed : [];
        } catch {
            return [];
        }
    },
    set: function (values) {
        try {
            localStorage.setItem(this.key, JSON.stringify(Array.isArray(values) ? values : []));
        } catch {
            // Favorites remain available in memory if browser storage is unavailable.
        }
    }
};

window.sessionHeartbeat = {
    timerId: null,
    async touch() {
        try {
            const statusResponse = await fetch('/session/status', {
                method: 'GET',
                credentials: 'same-origin',
                cache: 'no-store'
            });
            if (!statusResponse.ok) {
                return;
            }

            const status = await statusResponse.json();
            if (status.authenticated === false) {
                return;
            }

            await fetch('/session/touch', {
                method: 'GET',
                credentials: 'same-origin',
                cache: 'no-store'
            });
        } catch {
            // Keep the current UI available; a later heartbeat will retry.
        }
    },
    start() {
        if (window.sessionHeartbeat.timerId !== null) {
            return;
        }
        window.sessionHeartbeat.touch();
        window.sessionHeartbeat.timerId = window.setInterval(
            () => window.sessionHeartbeat.touch(),
            5 * 60 * 1000);
    },
    stop() {
        if (window.sessionHeartbeat.timerId === null) {
            return;
        }
        window.clearInterval(window.sessionHeartbeat.timerId);
        window.sessionHeartbeat.timerId = null;
    }
};

window.downloadBookingCalendar = function (fileName, calendar) {
    const blob = new Blob([calendar.replace(/\r?\n/g, '\r\n') + '\r\n'], {
        type: 'text/calendar;charset=utf-8'
    });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = fileName;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    URL.revokeObjectURL(url);
};

window.downloadOwnerBookingsCsv = function (fileName, csv) {
    const blob = new Blob(['\ufeff', csv], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = fileName;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    URL.revokeObjectURL(url);
};

window.timeZoneHelper = {
    getTimeZone: function () {
        return Intl.DateTimeFormat().resolvedOptions().timeZone;
    }
};

window.geoLocator = {
    fetchWithTimeout: function (url, options, timeoutMs) {
        const controller = new AbortController();
        const timer = setTimeout(() => controller.abort(), timeoutMs || 7000);

        return fetch(url, { ...(options || {}), signal: controller.signal })
            .then(response => {
                if (!response.ok) {
                    throw new Error('HTTP ' + response.status);
                }
                return response.json();
            })
            .finally(() => clearTimeout(timer));
    },

    getIpLocation: function () {
        return window.geoLocator.fetchWithTimeout('https://ipwho.is/', {}, 6500)
            .then(data => {
                if (!data || data.success === false) {
                    throw new Error('IP lookup failed');
                }
                return {
                    source: 'IP Network Fallback',
                    isFallback: true,
                    latitude: data.latitude,
                    longitude: data.longitude,
                    accuracy: 5000,
                    altitude: null,
                    ip: {
                        status: 'success',
                        country: data.country,
                        countryCode: data.country_code,
                        region: data.region_code,
                        regionName: data.region,
                        city: data.city,
                        zip: data.postal,
                        lat: data.latitude,
                        lon: data.longitude,
                        timezone: data.timezone ? data.timezone.id : null,
                        isp: data.connection ? data.connection.isp : null,
                        query: data.ip
                    }
                };
            });
    },

    getBrowserLocation: function (highAccuracy, timeoutMs) {
        return new Promise((resolve, reject) => {
            if (!('geolocation' in navigator)) {
                reject(new Error('Geolocation API not supported'));
                return;
            }

            navigator.geolocation.getCurrentPosition(
                position => resolve({
                    source: 'High-Precision GPS / Wi-Fi',
                    isFallback: false,
                    latitude: position.coords.latitude,
                    longitude: position.coords.longitude,
                    accuracy: position.coords.accuracy,
                    altitude: position.coords.altitude
                }),
                error => reject(error),
                {
                    enableHighAccuracy: highAccuracy !== false,
                    timeout: timeoutMs || 12000,
                    maximumAge: 0
                }
            );
        });
    },

    reverseGeocode: function (lat, lng) {
        const nominatimUrl = 'https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat=' +
            encodeURIComponent(lat) + '&lon=' + encodeURIComponent(lng) +
            '&zoom=18&addressdetails=1&accept-language=en';

        const bigDataCloudUrl = 'https://api.bigdatacloud.net/data/reverse-geocode-client?latitude=' +
            encodeURIComponent(lat) + '&longitude=' + encodeURIComponent(lng) +
            '&localityLanguage=en';

        return Promise.allSettled([
            window.geoLocator.fetchWithTimeout(nominatimUrl, { headers: { 'Accept': 'application/json' } }, 7000),
            window.geoLocator.fetchWithTimeout(bigDataCloudUrl, { headers: { 'Accept': 'application/json' } }, 7000)
        ]).then(results => {
            const nom = results[0].status === 'fulfilled' ? results[0].value : null;
            const bdc = results[1].status === 'fulfilled' ? results[1].value : null;
            const addr = (nom && nom.address) ? nom.address : {};
            const adminLevels = (bdc && bdc.localityInfo && Array.isArray(bdc.localityInfo.administrative))
                ? bdc.localityInfo.administrative
                : [];

            const norm = val => val ? String(val).trim().toLowerCase() : '';
            const isMetro = name => /\b(municipality|metropolitan|metro|city of|district municipality|local municipality)\b/i.test(name || '');
            const stripMetroPrefix = name => String(name || '')
                .replace(/^city of\s+/i, '')
                .replace(/\s+(metropolitan|local|district)?\s*municipality$/i, '')
                .trim();

            const country = addr.country || (bdc && bdc.countryName) || 'Unknown Country';
            const countryCode = (addr.country_code || (bdc && bdc.countryCode) || '').toUpperCase();
            const continent = (bdc && bdc.continent) || '';
            const stateRegion = addr.state || addr.province || (bdc && bdc.principalSubdivision) || '';

            let bdcAdminMuni = '';
            for (const lvl of adminLevels) {
                if (lvl && lvl.name && isMetro(lvl.name) && norm(lvl.name) !== norm(country)) {
                    bdcAdminMuni = lvl.name;
                    break;
                }
            }

            let rawMunicipality = addr.municipality ||
                (isMetro(addr.county) ? addr.county : '') ||
                (isMetro(addr.city) ? addr.city : '') ||
                bdcAdminMuni ||
                addr.county ||
                addr.state_district ||
                '';

            const bdcCity = (bdc && bdc.city) ? bdc.city : '';
            const city = [
                !isMetro(addr.city) ? addr.city : '',
                !isMetro(bdcCity) ? bdcCity : '',
                addr.town,
                addr.village,
                stripMetroPrefix(rawMunicipality),
                addr.city,
                bdcCity
            ].find(Boolean) || 'Unknown City';

            if (!rawMunicipality && isMetro(addr.city)) {
                rawMunicipality = addr.city;
            }
            const municipality = (rawMunicipality && norm(rawMunicipality) !== norm(city)) ? rawMunicipality : '';

            const areaCandidates = [
                addr.town,
                addr.city_district,
                addr.district,
                addr.borough,
                addr.suburb,
                addr.county,
                addr.state_district,
                stateRegion
            ].filter(Boolean);
            const area = areaCandidates.find(c => norm(c) !== norm(city) && norm(c) !== norm(rawMunicipality)) || stateRegion || city;

            const subareaCandidates = [
                addr.neighbourhood,
                addr.quarter,
                addr.residential,
                addr.suburb,
                addr.hamlet,
                addr.allotments,
                bdc && bdc.locality
            ].filter(Boolean);
            let subarea = subareaCandidates.find(c => norm(c) !== norm(area) && norm(c) !== norm(city) && norm(c) !== norm(rawMunicipality)) || '';
            if (!subarea && adminLevels.length > 0) {
                const finest = adminLevels[adminLevels.length - 1];
                if (finest && finest.name && norm(finest.name) !== norm(area) && norm(finest.name) !== norm(city) && norm(finest.name) !== norm(country)) {
                    subarea = finest.name;
                }
            }

            const road = addr.road || addr.pedestrian || addr.footway || addr.path || '';
            const houseNumber = addr.house_number ? addr.house_number + ' ' : '';
            const streetLine = (houseNumber + road).trim();
            if (!subarea) {
                subarea = streetLine || area || city;
            }
            const postalCode = addr.postcode || (bdc && bdc.postcode) || 'N/A';
            const fullAddress = (nom && nom.display_name)
                ? nom.display_name
                : [streetLine, subarea, area, city, municipality, stateRegion, postalCode !== 'N/A' ? postalCode : '', country]
                    .filter(Boolean)
                    .filter((val, idx, self) => self.indexOf(val) === idx)
                    .join(', ');

            return {
                country: country,
                countryCode: countryCode,
                continent: continent,
                city: city,
                municipality: municipality,
                area: area,
                postalCode: postalCode,
                stateRegion: stateRegion,
                subarea: subarea,
                road: streetLine || 'Not specified',
                fullAddress: fullAddress,
                provider: nom && bdc ? 'OSM + BigDataCloud Verified'
                    : nom ? 'OpenStreetMap Nominatim'
                    : bdc ? 'BigDataCloud Geo'
                    : 'Coordinate Fallback'
            };
        });
    },

    locate: function (highAccuracy) {
        return window.geoLocator.getBrowserLocation(highAccuracy, 12000)
            .catch(error => {
                const reason = error && error.code === 1 ? 'Location permission denied'
                    : error && error.code === 2 ? 'Position unavailable'
                    : error && error.code === 3 ? 'GPS timed out'
                    : (error && error.message) || 'GPS unavailable';
                const locationError = {
                    name: error && error.name ? error.name : 'GeolocationPositionError',
                    code: error && Number.isInteger(error.code) ? error.code : null,
                    message: error && error.message ? error.message : reason
                };
                return window.geoLocator.getIpLocation().then(ip => Object.assign(ip, {
                    fallbackReason: reason,
                    locationError: locationError
                }));
            });
    }
};
